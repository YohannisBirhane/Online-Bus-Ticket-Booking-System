using System.Data;
using BusBooking.Api.Contracts;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed class NotificationsAndFeedbackService(string connectionString)
{
    public async Task EnsureSchemaUpgradesAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            IF EXISTS (
                SELECT 1
                FROM sys.columns
                WHERE object_id = OBJECT_ID(N'dbo.Users')
                  AND name = N'profile_image'
                  AND max_length <> -1
            )
            BEGIN
                ALTER TABLE dbo.Users
                ALTER COLUMN profile_image nvarchar(max) NULL;
            END;
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public static async Task InsertNotificationAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        Guid userId,
        string title,
        string message,
        string notificationType,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            INSERT INTO dbo.Notifications
                (user_id, title, message, notification_type, is_read, created_at)
            VALUES
                (@userId, @title, @message, @notificationType, 0, SYSUTCDATETIME());
            """;
        command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        command.Parameters.Add("@title", SqlDbType.NVarChar, 200).Value = title;
        command.Parameters.Add("@message", SqlDbType.NVarChar, -1).Value = message;
        command.Parameters.Add("@notificationType", SqlDbType.VarChar, 30).Value = notificationType;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<NotificationItem>> GetNotificationsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        var items = new List<NotificationItem>();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT TOP (50) notification_id, title, message, notification_type, is_read, created_at
            FROM dbo.Notifications
            WHERE user_id = @userId
            ORDER BY created_at DESC, notification_id DESC;
            """;
        command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new NotificationItem(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetBoolean(4),
                DateTime.SpecifyKind(reader.GetDateTime(5), DateTimeKind.Utc)));
        }

        return items;
    }

    public async Task MarkReadAsync(
        Guid userId,
        long notificationId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.Notifications
            SET is_read = 1
            WHERE notification_id = @notificationId AND user_id = @userId;
            """;
        command.Parameters.Add("@notificationId", SqlDbType.BigInt).Value = notificationId;
        command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task MarkAllReadAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.Notifications
            SET is_read = 1
            WHERE user_id = @userId AND is_read = 0;
            """;
        command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<TripFeedbackSummary> SubmitFeedbackAsync(
        Guid passengerId,
        long tripId,
        int rating,
        string? comment,
        CancellationToken cancellationToken)
    {
        if (rating is < 1 or > 5)
        {
            throw new InvalidFeedbackException("Rating must be between 1 and 5 stars.");
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            string passengerName;
            await using (var checkCmd = connection.CreateCommand())
            {
                checkCmd.Transaction = transaction;
                checkCmd.CommandText = """
                    SELECT TOP (1) u.full_name
                    FROM dbo.Users AS u
                    INNER JOIN dbo.Bookings AS b ON b.passenger_id = u.user_id
                    INNER JOIN dbo.BookingSeats AS bs ON bs.booking_id = b.booking_id
                    INNER JOIN dbo.Tickets AS t ON t.booking_seat_id = bs.booking_seat_id
                    WHERE u.user_id = @passengerId
                      AND b.trip_id = @tripId
                      AND b.booking_status = 'Confirmed'
                      AND t.ticket_status IN ('Issued', 'Used');
                    """;
                checkCmd.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;
                checkCmd.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                var result = await checkCmd.ExecuteScalarAsync(cancellationToken);
                if (result is null or DBNull)
                {
                    throw new FeedbackNotAllowedException();
                }

                passengerName = (string)result;
            }

            var cleanComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
            long feedbackId;
            DateTime createdAt;

            await using (var existingCmd = connection.CreateCommand())
            {
                existingCmd.Transaction = transaction;
                existingCmd.CommandText = """
                    SELECT feedback_id FROM dbo.Feedback
                    WHERE user_id = @passengerId AND trip_id = @tripId;
                    """;
                existingCmd.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;
                existingCmd.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                var existing = await existingCmd.ExecuteScalarAsync(cancellationToken);

                if (existing is not null and not DBNull)
                {
                    feedbackId = Convert.ToInt64(existing);
                    await using var updateCmd = connection.CreateCommand();
                    updateCmd.Transaction = transaction;
                    updateCmd.CommandText = """
                        UPDATE dbo.Feedback
                        SET rating = @rating, comment = @comment, created_at = SYSUTCDATETIME()
                        OUTPUT INSERTED.created_at
                        WHERE feedback_id = @feedbackId;
                        """;
                    updateCmd.Parameters.Add("@rating", SqlDbType.SmallInt).Value = (short)rating;
                    updateCmd.Parameters.Add("@comment", SqlDbType.NVarChar, -1).Value =
                        (object?)cleanComment ?? DBNull.Value;
                    updateCmd.Parameters.Add("@feedbackId", SqlDbType.BigInt).Value = feedbackId;
                    createdAt = DateTime.SpecifyKind(
                        (DateTime)(await updateCmd.ExecuteScalarAsync(cancellationToken))!,
                        DateTimeKind.Utc);
                }
                else
                {
                    await using var insertCmd = connection.CreateCommand();
                    insertCmd.Transaction = transaction;
                    insertCmd.CommandText = """
                        INSERT INTO dbo.Feedback (user_id, trip_id, rating, comment, created_at)
                        OUTPUT INSERTED.feedback_id, INSERTED.created_at
                        VALUES (@passengerId, @tripId, @rating, @comment, SYSUTCDATETIME());
                        """;
                    insertCmd.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;
                    insertCmd.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                    insertCmd.Parameters.Add("@rating", SqlDbType.SmallInt).Value = (short)rating;
                    insertCmd.Parameters.Add("@comment", SqlDbType.NVarChar, -1).Value =
                        (object?)cleanComment ?? DBNull.Value;
                    await using var reader = await insertCmd.ExecuteReaderAsync(cancellationToken);
                    await reader.ReadAsync(cancellationToken);
                    feedbackId = reader.GetInt64(0);
                    createdAt = DateTime.SpecifyKind(reader.GetDateTime(1), DateTimeKind.Utc);
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return new TripFeedbackSummary(
                feedbackId,
                tripId,
                passengerName,
                rating,
                cleanComment,
                createdAt);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}

public sealed class InvalidFeedbackException(string message) : Exception(message);
public sealed class FeedbackNotAllowedException : Exception { }
