using System.Data;
using BusBooking.Api.Contracts;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed class UserAccountService(string connectionString)
{
    public async Task<LoginResponse?> AuthenticateAsync(
        string email,
        string password,
        string roleName,
        CancellationToken cancellationToken)
    {
        if (roleName is not ("Passenger" or "Driver"))
        {
            return null;
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.user_id, u.full_name, u.password_hash, r.role_name
            FROM dbo.Users AS u
            INNER JOIN dbo.Roles AS r ON r.role_id = u.role_id
            WHERE u.email = @email
              AND u.account_status = 'Active'
              AND r.role_name = @roleName
              AND (
                  (@roleName = 'Driver' AND EXISTS (
                      SELECT 1 FROM dbo.Drivers AS d
                      WHERE d.user_id = u.user_id AND d.driver_status = 'Active'
                  ))
                  OR @roleName = 'Passenger'
              );
            """;
        command.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = email.Trim().ToLowerInvariant();
        command.Parameters.Add("@roleName", SqlDbType.VarChar, 30).Value = roleName;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        var userId = reader.GetGuid(0);
        var fullName = reader.GetString(1);
        var passwordHash = reader.GetString(2);
        var storedRoleName = reader.GetString(3);
        return PasswordHashing.Verify(password, passwordHash)
            ? new LoginResponse(true, "Login successful.", userId, fullName, storedRoleName)
            : null;
    }
}
