using System.Data;
using BusTicketBooking.API.DTOs;
using Microsoft.Data.SqlClient;

namespace BusTicketBooking.API.Services;

public sealed partial class MobileBookingService
{
    public async Task<LineupManagerDashboardResponse> GetLineupManagerDashboardAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);

        var profile = await GetProfileAsync(connection, userId, cancellationToken);
        var routes = await LoadRouteOptionsAsync(connection, null, cancellationToken);

        var drivers = new List<StationDriverOptionResponse>();
        await using (var driverCmd = connection.CreateCommand())
        {
            driverCmd.CommandText = """
                SELECT d.driver_id, u.user_id, u.full_name, u.phone_number,
                       COALESCE(b.bus_name, 'Bus ' + b.plate_number), b.plate_number,
                       r.route_id, r.route_name,
                       CASE WHEN EXISTS (
                           SELECT 1 FROM dbo.Trips t WHERE t.driver_id = d.driver_id AND t.trip_status IN ('Scheduled', 'Boarding', 'Started', 'Delayed')
                       ) THEN 1 ELSE 0 END AS has_active_trip,
                       dl.queue_position
                FROM dbo.Drivers d
                INNER JOIN dbo.Users u ON u.user_id = d.user_id
                INNER JOIN dbo.DriverAssignments da ON da.driver_id = d.driver_id
                INNER JOIN dbo.Buses b ON b.bus_id = da.bus_id
                INNER JOIN dbo.Routes r ON r.route_id = da.route_id
                LEFT JOIN dbo.DriverLineups dl ON dl.driver_id = d.driver_id AND dl.status IN ('Active', 'Waiting')
                WHERE u.account_status = 'Active'
                ORDER BY u.full_name;
                """;
            await using var reader = await driverCmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var pos = reader.IsDBNull(9) ? (int?)null : reader.GetInt32(9);
                drivers.Add(new StationDriverOptionResponse(
                    reader.GetGuid(0).ToString(),
                    reader.GetGuid(1).ToString(),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetString(5),
                    reader.GetInt64(6),
                    reader.GetString(7),
                    reader.GetInt32(8) == 1,
                    pos.HasValue,
                    pos));
            }
        }

        var allLineupEntries = await LoadAllActiveLineupEntriesAsync(connection, null, cancellationToken);

        var activeTripByRoute = new Dictionary<long, string>();
        await using (var tripCmd = connection.CreateCommand())
        {
            tripCmd.CommandText = """
                SELECT t.route_id, u.full_name
                FROM dbo.Trips t
                INNER JOIN dbo.Drivers d ON d.driver_id = t.driver_id
                INNER JOIN dbo.Users u ON u.user_id = d.user_id
                WHERE t.trip_status IN ('Scheduled', 'Boarding', 'Started', 'Delayed');
                """;
            await using var reader = await tripCmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                activeTripByRoute[reader.GetInt64(0)] = reader.GetString(1);
            }
        }

        var routeLineups = routes.Select(route =>
        {
            var queue = allLineupEntries
                .Where(e => e.RouteId == route.RouteId)
                .OrderBy(e => e.QueuePosition)
                .ToList();
            var hasTrip = activeTripByRoute.TryGetValue(route.RouteId, out var tripOwnerName);
            var activeDriverName = tripOwnerName ?? queue.FirstOrDefault(e => e.Status == "Active")?.DriverName;
            return new RouteLineupGroupResponse(
                route.RouteId,
                route.RouteName,
                route.Origin,
                route.Destination,
                hasTrip,
                activeDriverName,
                queue);
        }).ToList();

        return new LineupManagerDashboardResponse(profile, routes, drivers, routeLineups);
    }

    public async Task<LineupManagerDashboardResponse> CheckInDriverToLineupAsync(
        Guid managerUserId,
        CheckInDriverRequest request,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(request.DriverId, out var driverId))
        {
            throw new ArgumentException("Select a valid driver.");
        }

        if (request.RouteId <= 0)
        {
            throw new ArgumentException("Select a valid route.");
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            string routeName;
            await using (var routeCmd = connection.CreateCommand())
            {
                routeCmd.Transaction = transaction;
                routeCmd.CommandText = "SELECT route_name FROM dbo.Routes WHERE route_id = @routeId;";
                routeCmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = request.RouteId;
                var result = await routeCmd.ExecuteScalarAsync(cancellationToken);
                if (result is null or DBNull)
                {
                    throw new BookingNotFoundException("Selected route was not found.");
                }
                routeName = (string)result;
            }

            Guid driverUserId;
            string driverName;
            long currentRouteId;
            await using (var drvCmd = connection.CreateCommand())
            {
                drvCmd.Transaction = transaction;
                drvCmd.CommandText = """
                    SELECT d.user_id, u.full_name, da.route_id
                    FROM dbo.Drivers d WITH (UPDLOCK)
                    INNER JOIN dbo.Users u ON u.user_id = d.user_id
                    INNER JOIN dbo.DriverAssignments da ON da.driver_id = d.driver_id
                    WHERE d.driver_id = @driverId;
                    """;
                drvCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
                await using var reader = await drvCmd.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new BookingNotFoundException("Selected driver or bus assignment was not found.");
                }
                driverUserId = reader.GetGuid(0);
                driverName = reader.GetString(1);
                currentRouteId = reader.GetInt64(2);
            }

            await ValidateDriverAvailableForLineupAsync(connection, transaction, driverId, driverName, cancellationToken);
            await SyncDriverRouteForLineupAsync(connection, transaction, driverId, currentRouteId, request.RouteId, cancellationToken);
            var newPosition = await InsertLineupQueueEntryAsync(connection, transaction, request.RouteId, driverId, cancellationToken);

            var title = newPosition == 1
                ? "You Are the Active Driver (#1)"
                : $"Added to Station Lineup (#{newPosition})";
            var message = newPosition == 1
                ? $"You checked in for {routeName}. There is no active trip ahead of you, so you are #1 (Active Trip Owner) and can now add your trip."
                : $"You checked in for {routeName}. There is already an active trip/driver ahead, so you are in the lineup at position #{newPosition} ({newPosition - 1} driver(s) in front of you).";
            await InsertNotificationAsync(
                connection,
                transaction,
                driverUserId,
                title,
                message,
                newPosition == 1 ? "LineupActive" : "LineupJoined",
                null,
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return await GetLineupManagerDashboardAsync(managerUserId, cancellationToken);
    }

    public async Task<LineupManagerDashboardResponse> RemoveDriverFromLineupAsync(
        Guid managerUserId,
        long lineupId,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            long routeId;
            Guid driverId;
            string status;
            await using (var selectCmd = connection.CreateCommand())
            {
                selectCmd.Transaction = transaction;
                selectCmd.CommandText = """
                    SELECT route_id, driver_id, status
                    FROM dbo.DriverLineups WITH (UPDLOCK)
                    WHERE lineup_id = @lineupId AND status IN ('Active', 'Waiting');
                    """;
                selectCmd.Parameters.Add("@lineupId", SqlDbType.BigInt).Value = lineupId;
                await using var reader = await selectCmd.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new BookingNotFoundException("That lineup entry was not found or already completed.");
                }
                routeId = reader.GetInt64(0);
                driverId = reader.GetGuid(1);
                status = reader.GetString(2);
            }

            if (status == "Active")
            {
                await using var activeTripCmd = connection.CreateCommand();
                activeTripCmd.Transaction = transaction;
                activeTripCmd.CommandText = """
                    SELECT COUNT(*) FROM dbo.Trips
                    WHERE driver_id = @driverId AND trip_status IN ('Scheduled', 'Boarding', 'Started', 'Delayed');
                    """;
                activeTripCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
                if (Convert.ToInt32(await activeTripCmd.ExecuteScalarAsync(cancellationToken)) > 0)
                {
                    throw new BookingConflictException("Cannot remove the active driver while they have an active scheduled trip.");
                }
            }

            await using (var cancelCmd = connection.CreateCommand())
            {
                cancelCmd.Transaction = transaction;
                cancelCmd.CommandText = """
                    UPDATE dbo.DriverLineups
                    SET status = 'Cancelled', completed_at = SYSUTCDATETIME()
                    WHERE lineup_id = @lineupId;
                    """;
                cancelCmd.Parameters.Add("@lineupId", SqlDbType.BigInt).Value = lineupId;
                await cancelCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            await AdvanceRouteLineupAsync(connection, transaction, routeId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return await GetLineupManagerDashboardAsync(managerUserId, cancellationToken);
    }
}
