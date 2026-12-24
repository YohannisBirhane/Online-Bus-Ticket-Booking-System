using System.Data;
using BusTicketBooking.API.DTOs;
using BusTicketBooking.API.Validation;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using ScriptUser = BusTicket.Data.Entities.ScriptSchema.User;

namespace BusTicketBooking.API.Services;

public sealed partial class MobileBookingService
{
    public async Task ChangePasswordAsync(
        Guid userId,
        MobileChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.OldPassword) || string.IsNullOrWhiteSpace(request.NewPassword))
        {
            throw new ArgumentException("Enter your current password and your new password.");
        }

        if (request.NewPassword.Length < 8)
        {
            throw new ArgumentException("New password must be at least 8 characters long.");
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);

        string currentHash;
        await using (var select = connection.CreateCommand())
        {
            select.CommandText = "SELECT password_hash FROM dbo.Users WHERE user_id = @userId;";
            select.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
            var result = await select.ExecuteScalarAsync(cancellationToken);
            if (result is null or DBNull)
            {
                throw new BookingNotFoundException("User account not found.");
            }
            currentHash = (string)result;
        }

        var dummyUser = new ScriptUser { UserId = userId };
        var identityVerified = passwordHasher.VerifyHashedPassword(dummyUser, currentHash, request.OldPassword) != PasswordVerificationResult.Failed;
        var legacyVerified = !identityVerified &&
            currentHash.StartsWith("pbkdf2-sha256$", StringComparison.Ordinal) &&
            LegacyPasswordVerifier.Verify(request.OldPassword, currentHash);

        if (!identityVerified && !legacyVerified)
        {
            throw new ArgumentException("Your current password is incorrect.");
        }

        var newHash = passwordHasher.HashPassword(dummyUser, request.NewPassword);
        await using var update = connection.CreateCommand();
        update.CommandText = "UPDATE dbo.Users SET password_hash = @newHash, updated_at = SYSUTCDATETIME() WHERE user_id = @userId;";
        update.Parameters.Add("@newHash", SqlDbType.NVarChar, 255).Value = newHash;
        update.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        await update.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<ProfileResponse> UpdateProfileAsync(
        Guid userId,
        ProfileUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var fullName = request.FullName?.Trim();
        var phone = PassengerSignUpValidation.NormalizePhone(request.PhoneNumber);
        var email = request.Email?.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(fullName) ||
            fullName.Length is < 2 or > 100 ||
            phone.Length is < 7 or > 20 ||
            string.IsNullOrWhiteSpace(email))
        {
            throw new ArgumentException("Enter a valid name, email address, and phone number.");
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);

        await using (var checkEmail = connection.CreateCommand())
        {
            checkEmail.CommandText = "SELECT COUNT(*) FROM dbo.Users WHERE email = @email AND user_id <> @userId;";
            checkEmail.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = email;
            checkEmail.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
            if (Convert.ToInt32(await checkEmail.ExecuteScalarAsync(cancellationToken)) > 0)
            {
                throw new ArgumentException("An account with that email address already exists.");
            }
        }

        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.Users
            SET full_name = @fullName, phone_number = @phone, email = @email, username = @email, updated_at = SYSUTCDATETIME()
            WHERE user_id = @userId;
            """;
        command.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = fullName;
        command.Parameters.Add("@phone", SqlDbType.VarChar, 20).Value = phone;
        command.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = email;
        command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        var rows = await command.ExecuteNonQueryAsync(cancellationToken);
        if (rows == 0)
        {
            throw new BookingNotFoundException("That user account no longer exists.");
        }

        return await GetProfileAsync(connection, userId, cancellationToken);
    }

    public async Task<ProfileResponse> GetUserProfileAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await GetProfileAsync(connection, userId, cancellationToken);
    }

    private static async Task<ProfileResponse> GetProfileAsync(
        SqlConnection connection,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.full_name, u.email, u.phone_number, r.role_name
            FROM dbo.Users u
            INNER JOIN dbo.Roles r ON r.role_id = u.role_id
            WHERE u.user_id = @userId;
            """;
        command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new BookingNotFoundException("That user account no longer exists.");
        }

        return new ProfileResponse(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3));
    }
}
