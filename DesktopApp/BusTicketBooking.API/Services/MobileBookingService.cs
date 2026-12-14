using System.Data;
using BusBooking.Api.Contracts;
using BusBooking.Api.Validation;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed record AuthenticatedUser(
    Guid UserId,
    string FullName,
    string Email,
    string PhoneNumber,
    string RoleName);

public sealed class BookingConflictException(string message) : Exception(message);

public sealed class BookingNotFoundException(string message) : Exception(message);

public sealed partial class MobileBookingService(
    string connectionString,
    ILogger<MobileBookingService> logger)
{
    private static readonly TimeSpan SeatHoldDuration = TimeSpan.FromMinutes(5);

    public async Task<AuthenticatedUser?> AuthenticateAsync(
        string? email,
        string? password,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            return null;
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.user_id, u.full_name, u.email, u.phone_number, u.password_hash,
                   r.role_name, u.account_status
            FROM dbo.Users u
            INNER JOIN dbo.Roles r ON r.role_id = u.role_id
            WHERE u.email = @email;
            """;
        command.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = email.Trim().ToLowerInvariant();

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken) ||
            !string.Equals(reader.GetString(6), "Active", StringComparison.OrdinalIgnoreCase) ||
            !PasswordHasher.Verify(password, reader.GetString(4)))
        {
            return null;
        }

        return new AuthenticatedUser(
            reader.GetGuid(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetString(5));
    }

    public async Task<ProfileResponse> UpdateProfileAsync(
        Guid userId,
        ProfileUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var fullName = request.FullName?.Trim();
        var phone = PassengerSignUpValidation.NormalizePhone(request.PhoneNumber);
        if (string.IsNullOrWhiteSpace(fullName) ||
            fullName.Length is < 2 or > 100 ||
            phone.Length is < 7 or > 20)
        {
            throw new ArgumentException("Enter a name and a valid phone number.");
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.Users
            SET full_name = @fullName, phone_number = @phone, updated_at = SYSUTCDATETIME()
            WHERE user_id = @userId;
            """;
        command.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = fullName;
        command.Parameters.Add("@phone", SqlDbType.VarChar, 20).Value = phone;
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
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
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

    private static async Task ExpirePendingReservationsAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE dbo.SeatReservations
            SET status = 'Expired', reserved_until = NULL, updated_at = SYSUTCDATETIME()
            WHERE status = 'PendingPayment' AND reserved_until <= SYSUTCDATETIME();
            DELETE FROM dbo.SeatOccupancies
            WHERE occupancy_status = 'Held' AND reserved_until <= SYSUTCDATETIME();
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void AddFareParameter(SqlCommand command, decimal fare)
    {
        var parameter = command.Parameters.Add("@fare", SqlDbType.Decimal);
        parameter.Precision = 10;
        parameter.Scale = 2;
        parameter.Value = fare;
    }
}
