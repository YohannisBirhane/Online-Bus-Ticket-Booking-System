using System.Data;
using BusTicketBooking.API.DTOs;
using Microsoft.Data.SqlClient;

namespace BusTicketBooking.API.Services;

public sealed partial class MobileBookingService
{
    public async Task<FeedbackBoardResponse> GetFeedbackBoardAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);

        var drivers = new List<FeedbackRecipientDriverResponse>();
        await using (var drvCmd = connection.CreateCommand())
        {
            drvCmd.CommandText = """
                SELECT u.user_id, u.full_name, b.plate_number, r.route_name
                FROM dbo.Drivers d
                INNER JOIN dbo.Users u ON u.user_id = d.user_id
                INNER JOIN dbo.DriverAssignments da ON da.driver_id = d.driver_id
                INNER JOIN dbo.Buses b ON b.bus_id = da.bus_id
                INNER JOIN dbo.Routes r ON r.route_id = da.route_id
                WHERE u.account_status = 'Active'
                ORDER BY u.full_name;
                """;
            await using var reader = await drvCmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                drivers.Add(new FeedbackRecipientDriverResponse(
                    reader.GetGuid(0).ToString(),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3)));
            }
        }

        var received = await LoadFeedbackItemsAsync(connection, userId, isSentByUser: false, cancellationToken);
        var sent = await LoadFeedbackItemsAsync(connection, userId, isSentByUser: true, cancellationToken);

        return new FeedbackBoardResponse(drivers, received, sent);
    }

    public async Task<FeedbackItemResponse> SendFeedbackAsync(
        Guid senderUserId,
        string senderRole,
        SendFeedbackRequest request,
        CancellationToken cancellationToken)
    {
        var comment = request.Comment?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(comment))
        {
            throw new ArgumentException("Please enter your feedback message.");
        }
        if (comment.Length > 1000)
        {
            throw new ArgumentException("Feedback message must be 1000 characters or fewer.");
        }
        if (request.Rating is < 1 or > 5)
        {
            throw new ArgumentException("Rating must be between 1 and 5.");
        }

        var recipientType = request.RecipientType?.Trim() ?? string.Empty;
        if (string.Equals(senderRole, "Driver", StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(recipientType, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Drivers can only send feedback to the default system Admin.");
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var senderProfile = await GetProfileAsync(connection, senderUserId, cancellationToken);
        var (recipientUserId, recipientName, resolvedRecipientRole) =
            await ResolveFeedbackRecipientAsync(connection, recipientType, request.RecipientUserId, cancellationToken);

        var subject = string.IsNullOrWhiteSpace(request.Subject) ? null : request.Subject.Trim();
        if (subject?.Length > 120)
        {
            subject = subject[..120];
        }

        long feedbackId;
        DateTime createdAt;
        await using (var insertCmd = connection.CreateCommand())
        {
            insertCmd.CommandText = """
                INSERT INTO dbo.Feedback
                    (user_id, trip_id, recipient_user_id, recipient_role, sender_role, subject, rating, comment, created_at)
                OUTPUT INSERTED.feedback_id, INSERTED.created_at
                VALUES
                    (@senderId, @tripId, @recipientId, @recipientRole, @senderRole, @subject, @rating, @comment, SYSUTCDATETIME());
                """;
            insertCmd.Parameters.Add("@senderId", SqlDbType.UniqueIdentifier).Value = senderUserId;
            insertCmd.Parameters.Add("@tripId", SqlDbType.BigInt).Value = (object?)request.TripId ?? DBNull.Value;
            insertCmd.Parameters.Add("@recipientId", SqlDbType.UniqueIdentifier).Value = recipientUserId;
            insertCmd.Parameters.Add("@recipientRole", SqlDbType.VarChar, 30).Value = resolvedRecipientRole;
            insertCmd.Parameters.Add("@senderRole", SqlDbType.VarChar, 30).Value = senderRole;
            insertCmd.Parameters.Add("@subject", SqlDbType.NVarChar, 120).Value = (object?)subject ?? DBNull.Value;
            insertCmd.Parameters.Add("@rating", SqlDbType.SmallInt).Value = (short)request.Rating;
            insertCmd.Parameters.Add("@comment", SqlDbType.NVarChar).Value = comment;

            await using var reader = await insertCmd.ExecuteReaderAsync(cancellationToken);
            await reader.ReadAsync(cancellationToken);
            feedbackId = reader.GetInt64(0);
            createdAt = reader.GetDateTime(1);
        }

        if (resolvedRecipientRole == "Driver")
        {
            var preview = comment.Length > 100 ? comment[..100] + "..." : comment;
            await InsertNotificationAsync(
                connection,
                null,
                recipientUserId,
                "New Passenger Feedback",
                $"{senderProfile.FullName} sent you {request.Rating}/5 feedback: \"{preview}\"",
                "Feedback",
                request.TripId,
                cancellationToken);
        }

        return new FeedbackItemResponse(
            feedbackId,
            senderProfile.FullName,
            senderRole,
            recipientName,
            resolvedRecipientRole,
            request.Rating,
            subject,
            comment,
            new DateTimeOffset(DateTime.SpecifyKind(createdAt, DateTimeKind.Utc)));
    }

    private static async Task<(Guid UserId, string Name, string Role)> ResolveFeedbackRecipientAsync(
        SqlConnection connection,
        string recipientType,
        string? requestedRecipientUserId,
        CancellationToken cancellationToken)
    {
        if (string.Equals(recipientType, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            await using var adminCmd = connection.CreateCommand();
            adminCmd.CommandText = """
                SELECT TOP 1 u.user_id
                FROM dbo.Users u
                INNER JOIN dbo.Roles r ON r.role_id = u.role_id
                WHERE r.role_name IN ('Admin', 'Administrator') AND u.account_status = 'Active'
                ORDER BY u.created_at ASC;
                """;
            var adminId = await adminCmd.ExecuteScalarAsync(cancellationToken);
            if (adminId is null or DBNull)
            {
                throw new BookingNotFoundException("No default system Admin account was found.");
            }
            return ((Guid)adminId, "System Admin (Default)", "Admin");
        }

        if (string.Equals(recipientType, "Driver", StringComparison.OrdinalIgnoreCase))
        {
            if (!Guid.TryParse(requestedRecipientUserId, out var recipientUserId))
            {
                throw new ArgumentException("Please select a driver by name.");
            }

            await using var driverCmd = connection.CreateCommand();
            driverCmd.CommandText = """
                SELECT u.full_name
                FROM dbo.Users u
                INNER JOIN dbo.Drivers d ON d.user_id = u.user_id
                WHERE u.user_id = @recipientUserId AND u.account_status = 'Active';
                """;
            driverCmd.Parameters.Add("@recipientUserId", SqlDbType.UniqueIdentifier).Value = recipientUserId;
            var nameObj = await driverCmd.ExecuteScalarAsync(cancellationToken);
            if (nameObj is null or DBNull)
            {
                throw new BookingNotFoundException("The selected driver was not found.");
            }
            return (recipientUserId, (string)nameObj, "Driver");
        }

        throw new ArgumentException("Select a valid recipient type (Driver or Admin).");
    }

    private static async Task<IReadOnlyList<FeedbackItemResponse>> LoadFeedbackItemsAsync(
        SqlConnection connection,
        Guid userId,
        bool isSentByUser,
        CancellationToken cancellationToken)
    {
        var list = new List<FeedbackItemResponse>();
        await using var cmd = connection.CreateCommand();
        var filterClause = isSentByUser ? "f.user_id = @userId" : "f.recipient_user_id = @userId";
        cmd.CommandText = $"""
            SELECT f.feedback_id,
                   su.full_name AS sender_name,
                   COALESCE(f.sender_role, sr.role_name) AS sender_role,
                   CASE
                       WHEN COALESCE(f.recipient_role, rr.role_name) IN ('Admin', 'Administrator') THEN N'System Admin (Default)'
                       ELSE COALESCE(ru.full_name, N'Driver')
                   END AS recipient_name,
                   COALESCE(f.recipient_role, rr.role_name, 'Admin') AS recipient_role,
                   CAST(f.rating AS int) AS rating,
                   f.subject,
                   COALESCE(f.comment, N'') AS comment,
                   f.created_at
            FROM dbo.Feedback f
            INNER JOIN dbo.Users su ON su.user_id = f.user_id
            INNER JOIN dbo.Roles sr ON sr.role_id = su.role_id
            LEFT JOIN dbo.Users ru ON ru.user_id = f.recipient_user_id
            LEFT JOIN dbo.Roles rr ON rr.role_id = ru.role_id
            WHERE {filterClause}
            ORDER BY f.created_at DESC, f.feedback_id DESC;
            """;
        cmd.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            list.Add(new FeedbackItemResponse(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetInt32(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.GetString(7),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(8), DateTimeKind.Utc))));
        }

        return list;
    }
}
