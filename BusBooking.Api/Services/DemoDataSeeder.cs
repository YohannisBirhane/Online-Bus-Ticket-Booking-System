using System.Data;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed class DemoDataSeeder(
    string connectionString,
    ILogger<DemoDataSeeder> logger)
{
    private static readonly (string Name, string Model, string LevelName, int Capacity, string Plate)[] Buses =
    [
        ("Abay Express 101", "Coach 45", "Premium", 45, "ET-B-10001"),
        ("Selam Bus 102", "Coach 40", "Standard", 40, "ET-B-10002"),
        ("Zemen Bus 103", "Coach 35", "Economy", 35, "ET-B-10003")
    ];

    private static readonly (string RouteName, string Destination, decimal Distance, int Minutes, decimal BasePrice)[] Routes =
    [
        ("Debre Berhan - Addis Ababa", "Addis Ababa", 130m, 180, 650m),
        ("Debre Berhan - Dessie", "Dessie", 180m, 240, 800m),
        ("Debre Berhan - Hawassa", "Hawassa", 410m, 480, 1100m)
    ];

    private static readonly (string Name, string Email, string Phone, string Role)[] Users =
    [
        ("Driver Abebe Kebede", "driver1@example.test", "+251911000001", "Driver"),
        ("Driver Bekele Tessema", "driver2@example.test", "+251911000002", "Driver"),
        ("Driver Chala Gemechu", "driver3@example.test", "+251911000003", "Driver"),
        ("Passenger Almaz Yohannes", "passenger1@example.test", "+251911000101", "Passenger"),
        ("Passenger Dawit Alemu", "passenger2@example.test", "+251911000102", "Passenger"),
        ("Passenger Tigist Haile", "passenger3@example.test", "+251911000103", "Passenger")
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
            var busLevelIds = await EnsureBusLevelsAsync(connection, transaction, cancellationToken);

            // Always ensure a Default Admin account and a Lineup Manager account exist.
            var adminRoleId = roleIds.TryGetValue("Admin", out var aId)
                ? aId
                : roleIds["Administrator"];
            await EnsureRoleUserExistsAsync(
                connection,
                transaction,
                ["Admin", "Administrator"],
                adminRoleId,
                "System Administrator",
                "admin@demo.invalid",
                "+251911000999",
                password,
                cancellationToken);

            await EnsureRoleUserExistsAsync(
                connection,
                transaction,
                ["LineupManager"],
                roleIds["LineupManager"],
                "Station Lineup Manager",
                "lineup@demo.invalid",
                "+251911000888",
                password,
                cancellationToken);

            var existingRoutesCount = await CountRowsAsync(connection, transaction, "dbo.Routes", cancellationToken);
            var existingDriversCount = await CountRowsAsync(connection, transaction, "dbo.Drivers", cancellationToken);

            if (existingRoutesCount == 0 && existingDriversCount == 0)
            {
                var userIds = await EnsureUsersAsync(connection, transaction, roleIds, password, cancellationToken);
                var driverIds = await EnsureDriversAsync(connection, transaction, userIds, cancellationToken);
                var routeIds = await EnsureRoutesAsync(connection, transaction, cancellationToken);
                var busIds = await EnsureBusesAsync(connection, transaction, busLevelIds, driverIds, cancellationToken);

                for (var index = 0; index < 3; index++)
                {
                    var driverEmail = $"driver{index + 1}@example.test";
                    var driverId = driverIds[driverEmail];
                    var busId = busIds[index];
                    var routeId = routeIds[index];
                    var price = Routes[index].BasePrice;

                    await EnsureDriverAssignmentAsync(
                        connection,
                        transaction,
                        driverId,
                        busId,
                        routeId,
                        price,
                        cancellationToken);
                }

                logger.LogInformation("Database seeded with initial passengers, drivers, buses, routes, admin, and lineup manager.");
            }
            else
            {
                logger.LogInformation("Verified existing database data and ensured Admin & LineupManager accounts.");
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static async Task<int> CountRowsAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string tableName,
        CancellationToken cancellationToken)
    {
        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = $"SELECT COUNT(*) FROM {tableName};";
        return Convert.ToInt32(await cmd.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task EnsureRoleUserExistsAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string[] roleNames,
        short targetRoleId,
        string fullName,
        string email,
        string phone,
        string password,
        CancellationToken cancellationToken)
    {
        await using var checkCmd = connection.CreateCommand();
        checkCmd.Transaction = transaction;
        var inList = string.Join(",", roleNames.Select((_, i) => $"@r{i}"));
        checkCmd.CommandText = $"""
            SELECT COUNT(*) FROM dbo.Users u
            INNER JOIN dbo.Roles r ON r.role_id = u.role_id
            WHERE r.role_name IN ({inList}) AND u.account_status = 'Active';
            """;
        for (var i = 0; i < roleNames.Length; i++)
        {
            checkCmd.Parameters.Add($"@r{i}", SqlDbType.VarChar, 30).Value = roleNames[i];
        }

        if (Convert.ToInt32(await checkCmd.ExecuteScalarAsync(cancellationToken)) > 0)
        {
            return;
        }

        await using var insertCmd = connection.CreateCommand();
        insertCmd.Transaction = transaction;
        insertCmd.CommandText = """
            IF NOT EXISTS (SELECT 1 FROM dbo.Users WHERE email = @email)
                INSERT INTO dbo.Users
                    (user_id, role_id, full_name, email, password_hash, phone_number,
                     profile_image, account_status, created_at)
                VALUES
                    (@userId, @roleId, @fullName, @email, @passwordHash, @phone,
                     NULL, 'Active', SYSUTCDATETIME());
            """;
        insertCmd.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = Guid.NewGuid();
        insertCmd.Parameters.Add("@roleId", SqlDbType.SmallInt).Value = targetRoleId;
        insertCmd.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = fullName;
        insertCmd.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = email;
        insertCmd.Parameters.Add("@passwordHash", SqlDbType.NVarChar, 255).Value = PasswordHasher.Hash(password);
        insertCmd.Parameters.Add("@phone", SqlDbType.VarChar, 20).Value = phone;
        await insertCmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<Dictionary<string, short>> GetRoleIdsAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        string[] requiredRoles = ["Passenger", "Driver", "LineupManager"];
        foreach (var roleName in requiredRoles)
        {
            await using var insertCmd = connection.CreateCommand();
            insertCmd.Transaction = transaction;
            insertCmd.CommandText = """
                IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE role_name = @roleName)
                    INSERT INTO dbo.Roles (role_name, description) VALUES (@roleName, @roleName);
                """;
            insertCmd.Parameters.Add("@roleName", SqlDbType.VarChar, 30).Value = roleName;
            await insertCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await using (var adminCmd = connection.CreateCommand())
        {
            adminCmd.Transaction = transaction;
            adminCmd.CommandText = """
                IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE role_name IN ('Admin', 'Administrator'))
                    INSERT INTO dbo.Roles (role_name, description) VALUES ('Admin', N'System Administrator');
                """;
            await adminCmd.ExecuteNonQueryAsync(cancellationToken);
        }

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

    private static async Task<Dictionary<string, short>> EnsureBusLevelsAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        var levels = new Dictionary<string, short>(StringComparer.OrdinalIgnoreCase);
        string[] names = ["Economy", "Standard", "Premium"];
        foreach (var name in names)
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                IF NOT EXISTS (SELECT 1 FROM dbo.BusLevels WHERE level_name = @name)
                    INSERT INTO dbo.BusLevels (level_name, description) VALUES (@name, @name);
                SELECT bus_level_id FROM dbo.BusLevels WHERE level_name = @name;
                """;
            command.Parameters.Add("@name", SqlDbType.VarChar, 30).Value = name;
            levels[name] = Convert.ToInt16(await command.ExecuteScalarAsync(cancellationToken));
        }

        return levels;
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

    private static async Task<Dictionary<string, Guid>> EnsureDriversAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        IReadOnlyDictionary<string, Guid> userIds,
        CancellationToken cancellationToken)
    {
        var drivers = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        string[] driverEmails = ["driver1@example.test", "driver2@example.test", "driver3@example.test"];

        foreach (var email in driverEmails)
        {
            var userId = userIds[email];
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                IF NOT EXISTS (SELECT 1 FROM dbo.Drivers WHERE user_id = @userId)
                    INSERT INTO dbo.Drivers (driver_id, user_id, driver_status, assigned_at)
                    VALUES (@driverId, @userId, 'Active', SYSUTCDATETIME());
                SELECT driver_id FROM dbo.Drivers WHERE user_id = @userId;
                """;
            var driverId = Guid.NewGuid();
            command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
            drivers[email] = (Guid)(await command.ExecuteScalarAsync(cancellationToken)
                ?? throw new InvalidOperationException($"Could not create driver record for '{email}'."));
        }

        return drivers;
    }

    private static async Task<long[]> EnsureBusesAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        IReadOnlyDictionary<string, short> busLevelIds,
        IReadOnlyDictionary<string, Guid> driverIds,
        CancellationToken cancellationToken)
    {
        var ids = new long[Buses.Length];
        for (var index = 0; index < Buses.Length; index++)
        {
            var bus = Buses[index];
            var driverEmail = $"driver{index + 1}@example.test";
            var driverId = driverIds[driverEmail];
            var levelId = busLevelIds[bus.LevelName];

            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                IF NOT EXISTS (SELECT 1 FROM dbo.Buses WHERE plate_number = @plate)
                    INSERT INTO dbo.Buses
                        (bus_level_id, plate_number, bus_name, bus_model, seat_capacity, status, driver_id)
                    VALUES
                        (@levelId, @plate, @name, @model, @capacity, 'Available', @driverId);
                SELECT bus_id FROM dbo.Buses WHERE plate_number = @plate;
                """;
            command.Parameters.Add("@levelId", SqlDbType.SmallInt).Value = levelId;
            command.Parameters.Add("@plate", SqlDbType.VarChar, 20).Value = bus.Plate;
            command.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = bus.Name;
            command.Parameters.Add("@model", SqlDbType.VarChar, 50).Value = bus.Model;
            command.Parameters.Add("@capacity", SqlDbType.Int).Value = bus.Capacity;
            command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            ids[index] = Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
        }

        return ids;
    }

    private static async Task<long[]> EnsureRoutesAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        var ids = new long[Routes.Length];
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
                        (route_name, origin, destination, distance_km, estimated_duration_minutes)
                    VALUES (@routeName, N'Debre Berhan', @destination, @distance, @minutes);
                SELECT route_id FROM dbo.Routes
                WHERE origin = N'Debre Berhan' AND destination = @destination;
                """;
            command.Parameters.Add("@routeName", SqlDbType.NVarChar, 100).Value = route.RouteName;
            command.Parameters.Add("@destination", SqlDbType.NVarChar, 100).Value = route.Destination;
            command.Parameters.Add("@distance", SqlDbType.Decimal).Value = route.Distance;
            command.Parameters.Add("@minutes", SqlDbType.Int).Value = route.Minutes;
            ids[index] = Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));
        }

        return ids;
    }

    private static async Task EnsureDriverAssignmentAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        Guid driverId,
        long busId,
        long routeId,
        decimal pricePerSeat,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            IF NOT EXISTS (SELECT 1 FROM dbo.DriverAssignments WHERE driver_id = @driverId)
                INSERT INTO dbo.DriverAssignments (driver_id, bus_id, route_id, price_per_seat)
                VALUES (@driverId, @busId, @routeId, @price);
            """;
        command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
        command.Parameters.Add("@busId", SqlDbType.BigInt).Value = busId;
        command.Parameters.Add("@routeId", SqlDbType.BigInt).Value = routeId;
        command.Parameters.Add("@price", SqlDbType.Decimal).Value = pricePerSeat;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
