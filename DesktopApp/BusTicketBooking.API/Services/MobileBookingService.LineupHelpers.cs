using System.Data;
using BusTicketBooking.API.DTOs;
using Microsoft.Data.SqlClient;

namespace BusTicketBooking.API.Services;

public sealed partial class MobileBookingService
{
    private static async Task ValidateDriverAvailableForLineupAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        Guid driverId,
        string driverName,
        CancellationToken cancellationToken)
    {
        await using (var tripCheck = connection.CreateCommand())
        {
            tripCheck.Transaction = transaction;
            tripCheck.CommandText = "SELECT COUNT(*) FROM dbo.Trips WHERE driver_id = @driverId AND trip_status IN ('Scheduled', 'Boarding', 'Started', 'Delayed');";
            tripCheck.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            if (Convert.ToInt32(await tripCheck.ExecuteScalarAsync(cancellationToken)) > 0)
            {
                throw new BookingConflictException($"{driverName} already has an active scheduled trip.");
            }
        }

        await using var lineupCheck = connection.CreateCommand();
        lineupCheck.Transaction = transaction;
        lineupCheck.CommandText = """
            SELECT TOP 1 r.route_name, dl.queue_position
            FROM dbo.DriverLineups dl
            INNER JOIN dbo.Routes r ON r.route_id = dl.route_id
            WHERE dl.driver_id = @driverId AND dl.status IN ('Active', 'Waiting');
            """;
        lineupCheck.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
        await using var reader = await lineupCheck.ExecuteReaderAsync(cancellationToken);
        if (await reader.ReadAsync(cancellationToken))
        {
            throw new BookingConflictException(
                $"{driverName} is already in the lineup for {reader.GetString(0)} at position #{reader.GetInt32(1)}.");
        }
    }

    private static async Task SyncDriverRouteForLineupAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        Guid driverId,
        long currentRouteId,
        long targetRouteId,
        CancellationToken cancellationToken)
    {
        if (currentRouteId != targetRouteId)
        {
            await using var updateAssignCmd = connection.CreateCommand();
            updateAssignCmd.Transaction = transaction;
            updateAssignCmd.CommandText = """
                DECLARE @routePrice decimal(10,2) = (
                    SELECT TOP 1 price_per_seat FROM dbo.DriverAssignments WHERE route_id = @routeId
                );
                UPDATE dbo.DriverAssignments
                SET route_id = @routeId,
                    price_per_seat = COALESCE(@routePrice, price_per_seat),
                    assigned_at = SYSUTCDATETIME()
                WHERE driver_id = @driverId;
                """;
            updateAssignCmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = targetRouteId;
            updateAssignCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            await updateAssignCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await using var syncExistingCmd = connection.CreateCommand();
        syncExistingCmd.Transaction = transaction;
        syncExistingCmd.CommandText = """
            INSERT INTO dbo.DriverLineups (route_id, driver_id, queue_position, status, entered_at, promoted_at)
            SELECT TOP 1 t.route_id, t.driver_id, 1, 'Active', t.created_at, t.created_at
            FROM dbo.Trips t
            WHERE t.route_id = @routeId
              AND t.trip_status IN ('Scheduled', 'Boarding', 'Started', 'Delayed')
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.DriverLineups dl
                  WHERE dl.route_id = @routeId AND dl.status IN ('Active', 'Waiting')
              );
            """;
        syncExistingCmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = targetRouteId;
        await syncExistingCmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<int> InsertLineupQueueEntryAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        long routeId,
        Guid driverId,
        CancellationToken cancellationToken)
    {
        await using var posCmd = connection.CreateCommand();
        posCmd.Transaction = transaction;
        posCmd.CommandText = """
            SELECT COALESCE(MAX(queue_position), 0)
            FROM dbo.DriverLineups WITH (UPDLOCK)
            WHERE route_id = @routeId AND status IN ('Active', 'Waiting');
            """;
        posCmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = routeId;
        var newPosition = Convert.ToInt32(await posCmd.ExecuteScalarAsync(cancellationToken)) + 1;
        var newStatus = newPosition == 1 ? "Active" : "Waiting";

        await using var insertCmd = connection.CreateCommand();
        insertCmd.Transaction = transaction;
        insertCmd.CommandText = """
            INSERT INTO dbo.DriverLineups (route_id, driver_id, queue_position, status, entered_at, promoted_at)
            VALUES (@routeId, @driverId, @pos, @status, SYSUTCDATETIME(),
                    CASE WHEN @status = 'Active' THEN SYSUTCDATETIME() ELSE NULL END);
            """;
        insertCmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = routeId;
        insertCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
        insertCmd.Parameters.Add("@pos", SqlDbType.Int).Value = newPosition;
        insertCmd.Parameters.Add("@status", SqlDbType.VarChar, 20).Value = newStatus;
        await insertCmd.ExecuteNonQueryAsync(cancellationToken);
        return newPosition;
    }

    private static async Task CompleteDriverLineupAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        Guid driverId,
        long fallbackRouteId,
        CancellationToken cancellationToken)
    {
        long? activeLineupRouteId = null;
        await using (var findLineupCmd = connection.CreateCommand())
        {
            findLineupCmd.Transaction = transaction;
            findLineupCmd.CommandText = """
                SELECT TOP 1 route_id
                FROM dbo.DriverLineups WITH (UPDLOCK)
                WHERE driver_id = @driverId AND status IN ('Active', 'Waiting');
                """;
            findLineupCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            var routeObj = await findLineupCmd.ExecuteScalarAsync(cancellationToken);
            if (routeObj is not null and not DBNull)
            {
                activeLineupRouteId = Convert.ToInt64(routeObj);
            }
        }

        await using (var completeLineupCmd = connection.CreateCommand())
        {
            completeLineupCmd.Transaction = transaction;
            completeLineupCmd.CommandText = """
                UPDATE dbo.DriverLineups
                SET status = 'Completed', completed_at = SYSUTCDATETIME()
                WHERE driver_id = @driverId AND status IN ('Active', 'Waiting');
                """;
            completeLineupCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            await completeLineupCmd.ExecuteNonQueryAsync(cancellationToken);
        }

        await AdvanceRouteLineupAsync(connection, transaction, activeLineupRouteId ?? fallbackRouteId, cancellationToken);
    }

    private static async Task<DriverLineupStatusResponse> GetDriverLineupStatusAsync(
        SqlConnection connection,
        Guid driverId,
        CancellationToken cancellationToken)
    {
        long? routeId = null;
        string? routeName = null;
        int queuePosition = 0;
        string? status = null;

        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = """
                SELECT TOP 1 dl.route_id, r.route_name, dl.queue_position, dl.status
                FROM dbo.DriverLineups dl
                INNER JOIN dbo.Routes r ON r.route_id = dl.route_id
                WHERE dl.driver_id = @driverId AND dl.status IN ('Active', 'Waiting')
                ORDER BY dl.lineup_id DESC;
                """;
            cmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                routeId = reader.GetInt64(0);
                routeName = reader.GetString(1);
                queuePosition = reader.GetInt32(2);
                status = reader.GetString(3);
            }
        }

        if (routeId is null)
        {
            return new DriverLineupStatusResponse(false, false, 0, 0, null, null, Array.Empty<LineupEntryResponse>());
        }

        var allEntries = await LoadAllActiveLineupEntriesAsync(connection, routeId.Value, cancellationToken);
        var isActive = string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase) && queuePosition == 1;
        return new DriverLineupStatusResponse(true, isActive, queuePosition, Math.Max(0, queuePosition - 1), routeId, routeName, allEntries);
    }

    private static async Task<IReadOnlyList<RouteOptionResponse>> LoadRouteOptionsAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        CancellationToken cancellationToken)
    {
        var routes = new List<RouteOptionResponse>();
        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = "SELECT route_id, route_name, origin, destination FROM dbo.Routes ORDER BY route_id;";
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            routes.Add(new RouteOptionResponse(reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
        }
        return routes;
    }
}
