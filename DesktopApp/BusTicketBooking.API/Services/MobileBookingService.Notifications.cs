using System.Data;
using BusTicketBooking.API.DTOs;
using Microsoft.Data.SqlClient;

namespace BusTicketBooking.API.Services;

public sealed partial class MobileBookingService
{
    public async Task<NotificationBoardResponse> GetNotificationsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await GenerateUpcomingTripNotificationsAsync(cancellationToken);

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var items = new List<NotificationResponse>();
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT notification_id, title, message, notification_type, is_read, created_at
            FROM dbo.Notifications
            WHERE user_id = @userId
            ORDER BY created_at DESC, notification_id DESC;
            """;
        cmd.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new NotificationResponse(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetBoolean(4),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(5), DateTimeKind.Utc))));
        }

        return new NotificationBoardResponse(items.Count(n => !n.IsRead), items);
    }

    public async Task MarkNotificationReadAsync(
        Guid userId,
        long notificationId,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE dbo.Notifications SET is_read = 1 WHERE notification_id = @notificationId AND user_id = @userId;";
        cmd.Parameters.Add("@notificationId", SqlDbType.BigInt).Value = notificationId;
        cmd.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        if (await cmd.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new BookingNotFoundException("Notification not found.");
        }
    }

    public async Task MarkAllNotificationsReadAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "UPDATE dbo.Notifications SET is_read = 1 WHERE user_id = @userId AND is_read = 0;";
        cmd.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task DeleteNotificationAsync(
        Guid userId,
        long notificationId,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM dbo.Notifications WHERE notification_id = @notificationId AND user_id = @userId;";
        cmd.Parameters.Add("@notificationId", SqlDbType.BigInt).Value = notificationId;
        cmd.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        if (await cmd.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new BookingNotFoundException("Notification not found.");
        }
    }

    public async Task DeleteAllNotificationsAsync(Guid userId, CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM dbo.Notifications WHERE user_id = @userId;";
        cmd.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task GenerateUpcomingTripNotificationsAsync(CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT DISTINCT
                bk.passenger_id,
                t.trip_id,
                r.origin,
                r.destination,
                COALESCE(b.bus_name, 'Bus ' + b.plate_number) AS bus_name,
                b.plate_number,
                t.departure_time
            FROM dbo.Tickets tk
            INNER JOIN dbo.BookingSeats bs ON bs.booking_seat_id = tk.booking_seat_id
            INNER JOIN dbo.Bookings bk ON bk.booking_id = bs.booking_id
            INNER JOIN dbo.Trips t ON t.trip_id = bk.trip_id
            INNER JOIN dbo.Routes r ON r.route_id = t.route_id
            INNER JOIN dbo.Buses b ON b.bus_id = t.bus_id
            WHERE tk.ticket_status = 'Issued'
              AND t.trip_status = 'Scheduled'
              AND t.departure_time > DATEADD(MINUTE, -10, SYSUTCDATETIME())
              AND t.departure_time <= DATEADD(MINUTE, 60, SYSUTCDATETIME())
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.Notifications n
                  WHERE n.user_id = bk.passenger_id
                    AND n.related_trip_id = t.trip_id
                    AND n.notification_type = 'TripReminder'
              );
            """;

        var dueList = new List<(Guid PassengerId, long TripId, string Origin, string Destination, string BusName, string Plate, DateTime DepartureUtc)>();
        await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                dueList.Add((
                    reader.GetGuid(0),
                    reader.GetInt64(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetString(5),
                    DateTime.SpecifyKind(reader.GetDateTime(6), DateTimeKind.Utc)));
            }
        }

        foreach (var item in dueList)
        {
            var minutesRemaining = Math.Max(0, (int)Math.Round((item.DepartureUtc - DateTime.UtcNow).TotalMinutes));
            var localDeparture = item.DepartureUtc.ToLocalTime();
            var timingText = minutesRemaining <= 1
                ? "departing now"
                : $"starting in about {minutesRemaining} minute(s)";

            await InsertNotificationAsync(
                connection,
                null,
                item.PassengerId,
                "Trip Starting Soon!",
                $"Reminder: Your trip from {item.Origin} to {item.Destination} on {item.BusName} (Plate {item.Plate}) is {timingText} at {localDeparture:MMM d, h:mm tt}. Please arrive at the station.",
                "TripReminder",
                item.TripId,
                cancellationToken);
        }
    }

    private static async Task InsertNotificationAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        Guid userId,
        string title,
        string message,
        string notificationType,
        long? relatedTripId,
        CancellationToken cancellationToken)
    {
        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            INSERT INTO dbo.Notifications
                (user_id, title, message, notification_type, is_read, related_trip_id, created_at)
            VALUES
                (@userId, @title, @message, @type, 0, @relatedTripId, SYSUTCDATETIME());
            """;
        cmd.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        cmd.Parameters.Add("@title", SqlDbType.NVarChar, 100).Value = title.Length > 100 ? title[..100] : title;
        cmd.Parameters.Add("@message", SqlDbType.NVarChar).Value = message;
        cmd.Parameters.Add("@type", SqlDbType.VarChar, 30).Value = notificationType;
        cmd.Parameters.Add("@relatedTripId", SqlDbType.BigInt).Value = (object?)relatedTripId ?? DBNull.Value;
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }
}
