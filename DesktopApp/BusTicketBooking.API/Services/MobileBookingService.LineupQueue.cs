using System.Data;
using BusTicketBooking.API.DTOs;
using Microsoft.Data.SqlClient;

namespace BusTicketBooking.API.Services;

public sealed partial class MobileBookingService
{
    private static async Task<IReadOnlyList<LineupEntryResponse>> LoadAllActiveLineupEntriesAsync(
        SqlConnection connection,
        long? filterRouteId,
        CancellationToken cancellationToken)
    {
        var entries = new List<LineupEntryResponse>();
        await using var cmd = connection.CreateCommand();
        var whereClause = filterRouteId.HasValue
            ? "WHERE dl.status IN ('Active', 'Waiting') AND dl.route_id = @routeId"
            : "WHERE dl.status IN ('Active', 'Waiting')";
        cmd.CommandText = $"""
            SELECT dl.lineup_id, dl.route_id, r.route_name, dl.driver_id,
                   u.full_name, u.phone_number,
                   COALESCE(b.bus_name, 'Bus ' + b.plate_number), b.plate_number,
                   dl.queue_position, dl.status,
                   CASE WHEN EXISTS (
                       SELECT 1 FROM dbo.Trips t
                       WHERE t.driver_id = dl.driver_id AND t.trip_status IN ('Scheduled', 'Boarding', 'Started', 'Delayed')
                   ) THEN 1 ELSE 0 END AS has_active_trip,
                   dl.entered_at
            FROM dbo.DriverLineups dl
            INNER JOIN dbo.Routes r ON r.route_id = dl.route_id
            INNER JOIN dbo.Drivers d ON d.driver_id = dl.driver_id
            INNER JOIN dbo.Users u ON u.user_id = d.user_id
            INNER JOIN dbo.DriverAssignments da ON da.driver_id = d.driver_id
            INNER JOIN dbo.Buses b ON b.bus_id = da.bus_id
            {whereClause}
            ORDER BY dl.route_id, dl.queue_position ASC, dl.entered_at ASC;
            """;
        if (filterRouteId.HasValue)
        {
            cmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = filterRouteId.Value;
        }

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            entries.Add(new LineupEntryResponse(
                reader.GetInt64(0),
                reader.GetInt64(1),
                reader.GetString(2),
                reader.GetGuid(3).ToString(),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.GetString(7),
                reader.GetInt32(8),
                reader.GetString(9),
                reader.GetInt32(10) == 1,
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(11), DateTimeKind.Utc))));
        }

        return entries;
    }

    private static async Task AdvanceRouteLineupAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        long routeId,
        CancellationToken cancellationToken)
    {
        var remaining = new List<(long LineupId, Guid DriverUserId, int OldPos, string OldStatus, string RouteName)>();
        await using (var selectCmd = connection.CreateCommand())
        {
            selectCmd.Transaction = transaction;
            selectCmd.CommandText = """
                SELECT dl.lineup_id, d.user_id, dl.queue_position, dl.status, r.route_name
                FROM dbo.DriverLineups dl WITH (UPDLOCK)
                INNER JOIN dbo.Drivers d ON d.driver_id = dl.driver_id
                INNER JOIN dbo.Routes r ON r.route_id = dl.route_id
                WHERE dl.route_id = @routeId AND dl.status IN ('Active', 'Waiting')
                ORDER BY dl.queue_position ASC, dl.entered_at ASC;
                """;
            selectCmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = routeId;
            await using var reader = await selectCmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                remaining.Add((
                    reader.GetInt64(0),
                    reader.GetGuid(1),
                    reader.GetInt32(2),
                    reader.GetString(3),
                    reader.GetString(4)));
            }
        }

        for (var i = 0; i < remaining.Count; i++)
        {
            var entry = remaining[i];
            var newPos = i + 1;
            var newStatus = newPos == 1 ? "Active" : "Waiting";
            var becameActive = newPos == 1 && !string.Equals(entry.OldStatus, "Active", StringComparison.OrdinalIgnoreCase);
            var movedForward = newPos < entry.OldPos;

            await using var updateCmd = connection.CreateCommand();
            updateCmd.Transaction = transaction;
            updateCmd.CommandText = """
                UPDATE dbo.DriverLineups
                SET queue_position = @newPos,
                    status = @newStatus,
                    promoted_at = CASE WHEN @becameActive = 1 THEN SYSUTCDATETIME() ELSE promoted_at END
                WHERE lineup_id = @lineupId;
                """;
            updateCmd.Parameters.Add("@newPos", SqlDbType.Int).Value = newPos;
            updateCmd.Parameters.Add("@newStatus", SqlDbType.VarChar, 20).Value = newStatus;
            updateCmd.Parameters.Add("@becameActive", SqlDbType.Bit).Value = becameActive ? 1 : 0;
            updateCmd.Parameters.Add("@lineupId", SqlDbType.BigInt).Value = entry.LineupId;
            await updateCmd.ExecuteNonQueryAsync(cancellationToken);

            if (becameActive)
            {
                await InsertNotificationAsync(
                    connection,
                    transaction,
                    entry.DriverUserId,
                    "You Are Now the Active Driver!",
                    $"The previous active trip on {entry.RouteName} was closed. You are now #1 (Active Trip Owner) in the lineup! You can now add your trip.",
                    "LineupActive",
                    null,
                    cancellationToken);
            }
            else if (movedForward)
            {
                var ahead = newPos - 1;
                await InsertNotificationAsync(
                    connection,
                    transaction,
                    entry.DriverUserId,
                    $"Lineup Moved Forward (#{newPos})",
                    $"You moved one step forward in the {entry.RouteName} lineup! Your new position is #{newPos} ({ahead} driver(s) in front of you).",
                    "LineupMoved",
                    null,
                    cancellationToken);
            }
        }
    }
}
