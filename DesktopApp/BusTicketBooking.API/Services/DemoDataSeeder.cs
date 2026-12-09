using System.Data;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed class DemoDataSeeder(
    string connectionString,
    ILogger<DemoDataSeeder> logger)
{
    private static readonly (string Name, string Model, string Level, int Capacity)[] Buses =
    [
        ("Demo Bus 101", "Coach 45", "Premium", 45),
        ("Demo Bus 102", "Coach 40", "Standard", 40),
        ("Demo Bus 103", "Coach 35", "Economy", 35)
    ];

    private static readonly (string Destination, decimal Distance, int Minutes, decimal Fare)[] Routes =
    [
        ("Addis Ababa", 130m, 180, 650m),
        ("Dessie", 180m, 240, 800m),
        ("Debre Markos", 240m, 300, 900m)
    ];

    private static readonly (string Name, string Email, string Phone, string Role)[] Users =
    [
        ("Demo Driver 1", "driver1@example.test", "+10000000001", "Driver"),
        ("Demo Driver 2", "driver2@example.test", "+10000000002", "Driver"),
        ("Demo Driver 3", "driver3@example.test", "+10000000003", "Driver"),
        ("Demo Passenger 1", "passenger1@example.test", "+10000000101", "Passenger"),
        ("Demo Passenger 2", "passenger2@example.test", "+10000000102", "Passenger"),
        ("Demo Passenger 3", "passenger3@example.test", "+10000000103", "Passenger"),
        ("Demo Administrator", "admin@example.test", "+10000000999", "Administrator")
    ];

    public async Task SeedAsync(string password, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            var roleIds = await GetRoleIdsAsync(connection, transaction, cancellationToken);
            var busIds = await EnsureBusesAsync(connection, transaction, cancellationToken);
            var routeIds = await EnsureRoutesAsync(connection, transaction, cancellationToken);
            var userIds = await EnsureUsersAsync(
                connection,
                transaction,
                roleIds,
                password,
                cancellationToken);

            for (var index = 0; index < 3; index++)
            {
                await EnsureDriverAssignmentAsync(
                    connection,
                    transaction,
                    userIds[$"driver{index + 1}@example.test"],
                    busIds[index],
                    routeIds[index],
                    cancellationToken);
                await EnsureTripAsync(
                    connection,
                    transaction,
                    userIds[$"driver{index + 1}@example.test"],
                    busIds[index],
                    routeIds[index],
                    Routes[index].Fare,
                    index,
                    cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            logger.LogInformation("Development fleet and sample accounts are ready.");
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static async Task<Dictionary<string, short>> GetRoleIdsAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        var roles = new Dictionary<string, short>(StringComparer.OrdinalIgnoreCase);
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT role_id, role_name FROM dbo.Roles;";
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            roles[reader.GetString(1)] = reader.GetInt16(0);
        }

        return roles;
    }

    private static async Task<int[]> EnsureBusesAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        var ids = new int[Buses.Length];
        for (var index = 0; index < Buses.Length; index++)
        {
            var bus = Buses[index];
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                IF NOT EXISTS (SELECT 1 FROM dbo.Buses WHERE bus_name = @name)
                    INSERT INTO dbo.Buses (bus_name, model, bus_level, seat_capacity)
                    VALUES (@name, @model, @level, @capacity);
                SELECT bus_id FROM dbo.Buses WHERE bus_name = @name;
                """;
            command.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = bus.Name;
            command.Parameters.Add("@model", SqlDbType.NVarChar, 100).Value = bus.Model;
            command.Parameters.Add("@level", SqlDbType.NVarChar, 30).Value = bus.Level;
            command.Parameters.Add("@capacity", SqlDbType.Int).Value = bus.Capacity;
            ids[index] = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
        }

        return ids;
    }

    private static async Task<int[]> EnsureRoutesAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        var ids = new int[Routes.Length];
        for (var index = 0; index < Routes.Length; index++)
        {
            var route = Routes[index];
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                IF NOT EXISTS (
                    SELECT 1 FROM dbo.Routes
                    WHERE origin = N'Debre Berhan' AND destination = @destination
                )
                    INSERT INTO dbo.Routes
                        (origin, destination, distance_km, estimated_duration_minutes, base_price)
                    VALUES (N'Debre Berhan', @destination, @distance, @minutes, @fare);
                SELECT route_id FROM dbo.Routes
                WHERE origin = N'Debre Berhan' AND destination = @destination;
                """;
            command.Parameters.Add("@destination", SqlDbType.NVarChar, 100).Value = route.Destination;
            command.Parameters.Add("@distance", SqlDbType.Decimal).Value = route.Distance;
            command.Parameters.Add("@minutes", SqlDbType.Int).Value = route.Minutes;
            command.Parameters.Add("@fare", SqlDbType.Decimal).Value = route.Fare;
            ids[index] = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
        }

        return ids;
    }

    private static async Task<Dictionary<string, Guid>> EnsureUsersAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        IReadOnlyDictionary<string, short> roleIds,
        string password,
        CancellationToken cancellationToken)
    {
        var users = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var user in Users)
        {
            if (!roleIds.TryGetValue(user.Role, out var roleId))
            {
                throw new InvalidOperationException($"Required role '{user.Role}' is missing.");
            }

            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE email = @email)
                    INSERT INTO dbo.Users
                        (user_id, role_id, full_name, email, password_hash, phone_number,
                         profile_image, account_status, created_at)
                    VALUES
                        (@userId, @roleId, @fullName, @email, @passwordHash, @phone,
                         NULL, 'Active', SYSUTCDATETIME());
                SELECT user_id FROM dbo.Users WHERE email = @email;
                """;
            var userId = Guid.NewGuid();
            command.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = user.Email;
            command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
            command.Parameters.Add("@roleId", SqlDbType.SmallInt).Value = roleId;
            command.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = user.Name;
            command.Parameters.Add("@passwordHash", SqlDbType.NVarChar, 255)
                .Value = PasswordHasher.Hash(password);
            command.Parameters.Add("@phone", SqlDbType.VarChar, 20).Value = user.Phone;
            users[user.Email] = (Guid)(await command.ExecuteScalarAsync(cancellationToken)
                ?? throw new InvalidOperationException($"Could not create seed user '{user.Email}'."));
        }

        return users;
    }

    private static async Task EnsureDriverAssignmentAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        Guid driverId,
        int busId,
        int routeId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            IF NOT EXISTS (SELECT 1 FROM dbo.DriverAssignments WHERE driver_id = @driverId)
                INSERT INTO dbo.DriverAssignments (driver_id, bus_id, route_id)
                VALUES (@driverId, @busId, @routeId);
            IF NOT EXISTS (
                SELECT 1 FROM dbo.DriverAssignments
                WHERE driver_id = @driverId AND bus_id = @busId AND route_id = @routeId
            )
                THROW 51000, 'A demo driver already has a different bus or route assignment.', 1;
            """;
        command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
        command.Parameters.Add("@busId", SqlDbType.Int).Value = busId;
        command.Parameters.Add("@routeId", SqlDbType.Int).Value = routeId;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task EnsureTripAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        Guid driverId,
        int busId,
        int routeId,
        decimal fare,
        int offset,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            IF NOT EXISTS (
                SELECT 1 FROM dbo.Trips
                WHERE driver_id = @driverId AND route_id = @routeId AND status = 'Scheduled'
            )
                INSERT INTO dbo.Trips
                    (trip_id, driver_id, bus_id, route_id, departure_time, fare)
                VALUES (@tripId, @driverId, @busId, @routeId, @departure, @fare);
            """;
        command.Parameters.Add("@tripId", SqlDbType.UniqueIdentifier).Value = Guid.NewGuid();
        command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
        command.Parameters.Add("@busId", SqlDbType.Int).Value = busId;
        command.Parameters.Add("@routeId", SqlDbType.Int).Value = routeId;
        command.Parameters.Add("@departure", SqlDbType.DateTime2)
            .Value = DateTime.UtcNow.Date.AddDays(1).AddHours(8 + offset * 2);
        command.Parameters.Add("@fare", SqlDbType.Decimal).Value = fare;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
