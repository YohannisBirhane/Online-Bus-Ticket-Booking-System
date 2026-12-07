using System.Data;
using System.Security.Cryptography;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed class PassengerSignUpService(
    string connectionString,
    ILogger<PassengerSignUpService> logger)
{
    private const string PassengerRoleName = "Passenger";

    public async Task EnsurePassengerRoleAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
            IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE role_name = @roleName)
            BEGIN
                INSERT INTO dbo.Roles (role_name, description)
                VALUES (@roleName, @description);
            END;
            """;
        command.Parameters.Add("@roleName", SqlDbType.VarChar, 30).Value = PassengerRoleName;
        command.Parameters.Add("@description", SqlDbType.NVarChar, 250).Value =
            "Passenger account for mobile ticket booking.";
        await command.ExecuteNonQueryAsync(cancellationToken);

        logger.LogInformation("Ensured the Passenger role exists in BusTicketManagementDB.");
    }

    public async Task<Guid> RegisterPassengerAsync(
        string fullName,
        string email,
        string password,
        string phoneNumber,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        short roleId;
        await using (var roleCommand = connection.CreateCommand())
        {
            roleCommand.CommandText = "SELECT role_id FROM dbo.Roles WHERE role_name = @roleName;";
            roleCommand.Parameters.Add("@roleName", SqlDbType.VarChar, 30).Value = PassengerRoleName;
            var roleResult = await roleCommand.ExecuteScalarAsync(cancellationToken);
            if (roleResult is null or DBNull)
            {
                throw new InvalidOperationException("The Passenger role is missing from dbo.Roles.");
            }

            roleId = Convert.ToInt16(roleResult);
        }

        var userId = Guid.NewGuid();
        var passwordHash = HashPassword(password);

        await using var insertCommand = connection.CreateCommand();
        insertCommand.CommandText = """
            INSERT INTO dbo.Users
                (user_id, role_id, full_name, email, password_hash, phone_number,
                 profile_image, account_status, created_at)
            VALUES
                (@userId, @roleId, @fullName, @email, @passwordHash, @phoneNumber,
                 NULL, 'Active', SYSUTCDATETIME());
            """;
        insertCommand.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        insertCommand.Parameters.Add("@roleId", SqlDbType.SmallInt).Value = roleId;
        insertCommand.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = fullName;
        insertCommand.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = email;
        insertCommand.Parameters.Add("@passwordHash", SqlDbType.NVarChar, 255).Value = passwordHash;
        insertCommand.Parameters.Add("@phoneNumber", SqlDbType.VarChar, 20).Value = phoneNumber;

        try
        {
            await insertCommand.ExecuteNonQueryAsync(cancellationToken);
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            throw new DuplicateEmailException();
        }

        return userId;
    }

    public async Task CheckDatabaseAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT 1;";
        await command.ExecuteScalarAsync(cancellationToken);
    }

    private static string HashPassword(string password)
    {
        const int iterations = 210_000;
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            iterations,
            HashAlgorithmName.SHA256,
            outputLength: 32);

        return $"pbkdf2-sha256${iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }
}

public sealed class DuplicateEmailException : Exception
{
}
