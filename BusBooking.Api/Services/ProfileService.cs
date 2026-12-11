using System.Data;
using System.Net.Mail;
using System.Text.RegularExpressions;
using BusBooking.Api.Contracts;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed class ProfileService(string connectionString)
{
    private static readonly Regex EthiopianPhonePattern =
        new(@"^\+251[0-9]{9}$", RegexOptions.Compiled);

    public static string NormalizePhone(string? phone)
    {
        var trimmed = (phone ?? string.Empty).Trim().Replace(" ", "").Replace("-", "");
        if (trimmed.StartsWith("09", StringComparison.Ordinal) && trimmed.Length == 10)
        {
            return "+251" + trimmed[1..];
        }
        if (trimmed.StartsWith("9", StringComparison.Ordinal) && trimmed.Length == 9)
        {
            return "+251" + trimmed;
        }
        if (trimmed.StartsWith("251", StringComparison.Ordinal) && trimmed.Length == 12)
        {
            return "+" + trimmed;
        }
        return trimmed;
    }

    public static string? ValidateProfile(UpdateUserProfileRequest request)
    {
        var fullName = request.FullName?.Trim();
        var email = request.Email?.Trim();
        var phoneNumber = NormalizePhone(request.PhoneNumber);

        if (string.IsNullOrWhiteSpace(fullName) || fullName.Length is < 2 or > 100)
        {
            return "Enter a full name between 2 and 100 characters.";
        }

        if (string.IsNullOrWhiteSpace(email) ||
            email.Length > 254 ||
            !MailAddress.TryCreate(email, out var address) ||
            !string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase))
        {
            return "Enter a valid email address.";
        }

        if (string.IsNullOrWhiteSpace(phoneNumber) ||
            !EthiopianPhonePattern.IsMatch(phoneNumber))
        {
            return "Enter a valid Ethiopian phone number (+251 followed by 9 digits).";
        }

        if (request.ProfileImage is { Length: > 700_000 } ||
            (request.ProfileImage is { Length: > 0 } &&
             !request.ProfileImage.StartsWith("data:image/jpeg;base64,", StringComparison.Ordinal)))
        {
            return "Choose a JPEG profile picture smaller than 500 KB.";
        }

        return string.IsNullOrEmpty(request.CurrentPassword)
            ? "Enter your current password to save profile changes."
            : null;
    }

    public async Task<UserProfileResponse?> GetAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        UserProfileResponse? profile = null;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT u.user_id, r.role_name, u.full_name, u.email, u.phone_number, u.profile_image
                FROM dbo.Users AS u
                INNER JOIN dbo.Roles AS r ON r.role_id = u.role_id
                WHERE u.user_id = @userId
                  AND u.account_status = 'Active'
                  AND r.role_name IN ('Passenger', 'Driver');
                """;
            command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            profile = new UserProfileResponse(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetString(5));
        }

        if (profile.RoleName == "Driver")
        {
            var assignment = await new DriverOperationsService(connectionString)
                .GetAssignmentSummaryAsync(connection, userId, cancellationToken);
            profile = profile with { DriverAssignment = assignment };
        }

        return profile;
    }

    public async Task<UserProfileResponse> UpdateAsync(
        Guid userId,
        UpdateUserProfileRequest request,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var userSecurity = await GetSecurityInfoAsync(
                connection,
                transaction,
                userId,
                cancellationToken);
            if (userSecurity is null)
            {
                throw new ProfileNotFoundException();
            }
            if (!PasswordHashing.Verify(request.CurrentPassword!, userSecurity.PasswordHash))
            {
                throw new ProfilePasswordMismatchException();
            }
            if (userSecurity.RoleName == "Driver" &&
                !string.Equals(userSecurity.ProfileImage ?? string.Empty, request.ProfileImage ?? string.Empty, StringComparison.Ordinal))
            {
                throw new ProfilePhotoNotAllowedException();
            }

            var normalizedPhone = NormalizePhone(request.PhoneNumber);
            var normalizedEmail = request.Email!.Trim().ToLowerInvariant();
            var trimmedName = request.FullName!.Trim();
            var imageValue = userSecurity.RoleName == "Driver"
                ? userSecurity.ProfileImage
                : string.IsNullOrWhiteSpace(request.ProfileImage) ? null : request.ProfileImage;

            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE dbo.Users
                SET full_name = @fullName,
                    email = @email,
                    phone_number = @phoneNumber,
                    profile_image = @profileImage,
                    updated_at = SYSUTCDATETIME()
                WHERE user_id = @userId
                  AND account_status = 'Active'
                  AND role_id IN (
                      SELECT role_id FROM dbo.Roles WHERE role_name IN ('Passenger', 'Driver')
                  );
                """;
            command.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = trimmedName;
            command.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = normalizedEmail;
            command.Parameters.Add("@phoneNumber", SqlDbType.VarChar, 20).Value = normalizedPhone;
            command.Parameters.Add("@profileImage", SqlDbType.NVarChar, -1).Value =
                (object?)imageValue ?? DBNull.Value;
            command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;

            if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
            {
                throw new ProfileNotFoundException();
            }

            await transaction.CommitAsync(cancellationToken);

            return (await GetAsync(userId, cancellationToken))
                ?? throw new ProfileNotFoundException();
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new DuplicateProfileEmailException();
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var userSecurity = await GetSecurityInfoAsync(
                connection,
                transaction,
                userId,
                cancellationToken);
            if (userSecurity is null)
            {
                throw new ProfileNotFoundException();
            }
            if (!PasswordHashing.Verify(currentPassword, userSecurity.PasswordHash))
            {
                throw new ProfilePasswordMismatchException();
            }

            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                UPDATE dbo.Users
                SET password_hash = @passwordHash, updated_at = SYSUTCDATETIME()
                WHERE user_id = @userId AND account_status = 'Active';
                """;
            command.Parameters.Add("@passwordHash", SqlDbType.NVarChar, 510).Value =
                PasswordHashing.Hash(newPassword);
            command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
            if (await command.ExecuteNonQueryAsync(cancellationToken) != 1)
            {
                throw new ProfileNotFoundException();
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public static string? ValidateNewPassword(string? password)
    {
        return string.IsNullOrEmpty(password) ||
               password.Length is < 8 or > 128 ||
               !password.Any(char.IsLetter) ||
               !password.Any(char.IsDigit)
            ? "Use 8 to 128 characters with at least one letter and one number."
            : null;
    }

    private static async Task<ProfileSecurityInfo?> GetSecurityInfoAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT r.role_name, u.password_hash, u.profile_image
            FROM dbo.Users AS u
            INNER JOIN dbo.Roles AS r ON r.role_id = u.role_id
            WHERE u.user_id = @userId
              AND u.account_status = 'Active'
              AND r.role_name IN ('Passenger', 'Driver');
            """;
        command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new ProfileSecurityInfo(
            reader.GetString(0),
            reader.GetString(1),
            reader.IsDBNull(2) ? null : reader.GetString(2));
    }

    private sealed record ProfileSecurityInfo(string RoleName, string PasswordHash, string? ProfileImage);
}

public sealed class ProfilePasswordMismatchException : Exception { }
public sealed class ProfileNotFoundException : Exception { }
public sealed class DuplicateProfileEmailException : Exception { }
public sealed class ProfilePhotoNotAllowedException : Exception { }
