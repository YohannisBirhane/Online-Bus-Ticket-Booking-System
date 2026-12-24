using System.Data;
using BusTicketBooking.API.DTOs;
using Microsoft.Data.SqlClient;

namespace BusTicketBooking.API.Services;

public sealed partial class MobileBookingService
{
    public async Task<BatchReservationResponse> SimulatePaymentBatchAsync(
        Guid passengerId,
        IReadOnlyList<string> reservationIds,
        bool succeeded,
        CancellationToken cancellationToken)
    {
        if (reservationIds == null || reservationIds.Count == 0)
        {
            throw new ArgumentException("Select valid reservations.");
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        var updatedReservations = new List<ReservationResponse>();
        string? plateNumber = null;
        string tripIdStr = "";

        try
        {
            var distinctBookingIds = reservationIds
                .Select(r => long.TryParse(r, out var id) ? id : (long?)null)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .Distinct()
                .ToList();

            foreach (var bookingId in distinctBookingIds)
            {
                await using var select = connection.CreateCommand();
                select.Transaction = transaction;
                select.CommandText = """
                    SELECT b.trip_id, b.total_amount, b.booking_status, bus.plate_number,
                           (SELECT MIN(ts.hold_expires_at) FROM dbo.BookingSeats bs INNER JOIN dbo.TripSeats ts ON ts.trip_seat_id = bs.trip_seat_id WHERE bs.booking_id = b.booking_id)
                    FROM dbo.Bookings b WITH (UPDLOCK)
                    INNER JOIN dbo.Trips tr ON tr.trip_id = b.trip_id
                    INNER JOIN dbo.Buses bus ON bus.bus_id = tr.bus_id
                    WHERE b.booking_id = @bookingId AND b.passenger_id = @passengerId;
                    """;
                select.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                select.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

                long tripId;
                decimal bookingAmount;
                string bookingStatus;
                DateTime? holdExpiresAt;
                await using (var reader = await select.ExecuteReaderAsync(cancellationToken))
                {
                    if (!await reader.ReadAsync(cancellationToken))
                    {
                        throw new BookingNotFoundException($"Reservation {bookingId} not found.");
                    }

                    tripId = reader.GetInt64(0);
                    tripIdStr = tripId.ToString();
                    bookingAmount = reader.GetDecimal(1);
                    bookingStatus = reader.GetString(2);
                    plateNumber = reader.GetString(3);
                    holdExpiresAt = reader.IsDBNull(4) ? null : reader.GetDateTime(4);
                }

                if (bookingStatus != "Pending" && bookingStatus != "AwaitingPayment")
                {
                    throw new BookingConflictException("This reservation is no longer awaiting payment.");
                }

                var expired = holdExpiresAt is null || holdExpiresAt <= DateTime.UtcNow;
                var finalStatus = expired ? "Expired" : succeeded ? "Paid" : "Cancelled";

                if (expired)
                {
                    await using var updateExp = connection.CreateCommand();
                    updateExp.Transaction = transaction;
                    updateExp.CommandText = """
                        UPDATE dbo.Bookings SET booking_status = 'Expired', updated_at = SYSUTCDATETIME() WHERE booking_id = @bookingId;
                        UPDATE dbo.BookingSeats SET booking_seat_status = 'Expired' WHERE booking_id = @bookingId;
                        UPDATE ts SET ts.seat_status = 'Available', ts.hold_expires_at = NULL
                        FROM dbo.TripSeats ts
                        INNER JOIN dbo.BookingSeats bs ON bs.trip_seat_id = ts.trip_seat_id
                        WHERE bs.booking_id = @bookingId;
                        """;
                    updateExp.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                    await updateExp.ExecuteNonQueryAsync(cancellationToken);
                }
                else if (succeeded)
                {
                    await using var updatePaid = connection.CreateCommand();
                    updatePaid.Transaction = transaction;
                    updatePaid.CommandText = """
                        UPDATE dbo.Bookings SET booking_status = 'Confirmed', updated_at = SYSUTCDATETIME() WHERE booking_id = @bookingId;
                        UPDATE dbo.BookingSeats SET booking_seat_status = 'Confirmed' WHERE booking_id = @bookingId;
                        UPDATE ts SET ts.seat_status = 'Booked', ts.hold_expires_at = NULL
                        FROM dbo.TripSeats ts
                        INNER JOIN dbo.BookingSeats bs ON bs.trip_seat_id = ts.trip_seat_id
                        WHERE bs.booking_id = @bookingId;

                        INSERT INTO dbo.Payments (booking_id, payment_provider, transaction_reference, amount, currency, payment_status, paid_at, created_at)
                        VALUES (@bookingId, 'CBE_Birr', @txRef, @amount, 'ETB', 'Successful', SYSUTCDATETIME(), SYSUTCDATETIME());

                        INSERT INTO dbo.Tickets (booking_seat_id, ticket_number, qr_code_token, ticket_status, issued_at)
                        SELECT bs.booking_seat_id,
                               'TKT-' + UPPER(LEFT(REPLACE(CONVERT(varchar(36), NEWID()), '-', ''), 12)),
                               NEWID(),
                               'Issued',
                               SYSUTCDATETIME()
                        FROM dbo.BookingSeats bs
                        WHERE bs.booking_id = @bookingId
                          AND NOT EXISTS (SELECT 1 FROM dbo.Tickets tk WHERE tk.booking_seat_id = bs.booking_seat_id);
                        """;
                    updatePaid.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                    updatePaid.Parameters.Add("@txRef", SqlDbType.VarChar, 100).Value = $"TXN-{Guid.NewGuid():N}".Substring(0, 16);
                    updatePaid.Parameters.Add("@amount", SqlDbType.Decimal).Value = bookingAmount;
                    await updatePaid.ExecuteNonQueryAsync(cancellationToken);
                }
                else
                {
                    await using var updateFail = connection.CreateCommand();
                    updateFail.Transaction = transaction;
                    updateFail.CommandText = """
                        UPDATE dbo.Bookings SET booking_status = 'Cancelled', updated_at = SYSUTCDATETIME() WHERE booking_id = @bookingId;
                        UPDATE dbo.BookingSeats SET booking_seat_status = 'Cancelled' WHERE booking_id = @bookingId;
                        UPDATE ts SET ts.seat_status = 'Available', ts.hold_expires_at = NULL
                        FROM dbo.TripSeats ts
                        INNER JOIN dbo.BookingSeats bs ON bs.trip_seat_id = ts.trip_seat_id
                        WHERE bs.booking_id = @bookingId;
                        """;
                    updateFail.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                    await updateFail.ExecuteNonQueryAsync(cancellationToken);
                }

                await using var seatsCmd = connection.CreateCommand();
                seatsCmd.Transaction = transaction;
                seatsCmd.CommandText = """
                    SELECT ts.seat_number, bs.seat_price, tk.ticket_number
                    FROM dbo.BookingSeats bs
                    INNER JOIN dbo.TripSeats ts ON ts.trip_seat_id = bs.trip_seat_id
                    LEFT JOIN dbo.Tickets tk ON tk.booking_seat_id = bs.booking_seat_id
                    WHERE bs.booking_id = @bookingId;
                    """;
                seatsCmd.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                await using var seatReader = await seatsCmd.ExecuteReaderAsync(cancellationToken);
                while (await seatReader.ReadAsync(cancellationToken))
                {
                    var seatNum = int.Parse(seatReader.GetString(0));
                    var seatPrice = seatReader.GetDecimal(1);
                    var seatTicketNumber = seatReader.IsDBNull(2) ? null : seatReader.GetString(2);
                    updatedReservations.Add(new ReservationResponse(
                        bookingId.ToString(),
                        tripIdStr,
                        seatNum,
                        seatPrice,
                        finalStatus,
                        null,
                        seatTicketNumber,
                        plateNumber));
                }
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return new BatchReservationResponse(
            tripIdStr,
            updatedReservations,
            updatedReservations.Sum(r => r.TotalAmount),
            updatedReservations.FirstOrDefault()?.Status ?? "Processed",
            null,
            plateNumber);
    }

    public async Task<IReadOnlyList<PassengerTicketResponse>> GetPassengerTicketsAsync(
        Guid passengerId,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        var settings = await LoadCancellationSettingsAsync(connection, null, cancellationToken);

        var tickets = new List<PassengerTicketResponse>();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT tk.ticket_id, tk.ticket_number, t.trip_id, r.origin, r.destination, COALESCE(b.bus_name, 'Bus ' + b.plate_number), bl.level_name, b.plate_number,
                   CAST(ts.seat_number AS varchar(10)) AS seat_numbers,
                   1 AS seats_bought,
                   bs.seat_price, tk.issued_at, t.departure_time, tk.ticket_status
            FROM dbo.Tickets tk
            INNER JOIN dbo.BookingSeats bs ON bs.booking_seat_id = tk.booking_seat_id
            INNER JOIN dbo.TripSeats ts ON ts.trip_seat_id = bs.trip_seat_id
            INNER JOIN dbo.Bookings bk ON bk.booking_id = bs.booking_id
            INNER JOIN dbo.Trips t ON t.trip_id = bk.trip_id
            INNER JOIN dbo.Routes r ON r.route_id = t.route_id
            INNER JOIN dbo.Buses b ON b.bus_id = t.bus_id
            INNER JOIN dbo.BusLevels bl ON bl.bus_level_id = b.bus_level_id
            WHERE bk.passenger_id = @passengerId AND tk.ticket_status IN ('Issued', 'Used', 'Scanned')
            ORDER BY tk.issued_at DESC;
            """;
        command.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            tickets.Add(new PassengerTicketResponse(
                reader.GetInt64(0).ToString(),
                reader.GetString(1),
                reader.GetInt64(2).ToString(),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.GetString(7),
                reader.GetString(8),
                reader.GetInt32(9),
                reader.GetDecimal(10),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(11), DateTimeKind.Utc)),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(12), DateTimeKind.Utc)),
                reader.GetString(13),
                settings.RefundFeePercent,
                settings.AllowRefunds));
        }

        return tickets;
    }

    public async Task DeletePassengerTicketAsync(
        Guid passengerId,
        long ticketId,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            var ticketInfo = await LoadTicketForCancellationAsync(connection, transaction, passengerId, ticketId, cancellationToken);
            var settings = await LoadCancellationSettingsAsync(connection, transaction, cancellationToken);

            ValidateCancellationAllowed(ticketInfo, settings);

            await CancelTicketAndReleaseSeatAsync(connection, transaction, ticketId, ticketInfo, cancellationToken);
            await UpdateBookingAfterSeatCancelAsync(connection, transaction, ticketInfo, cancellationToken);

            if (settings.AllowRefunds)
            {
                await ApplyTicketCancellationRefundAsync(connection, transaction, ticketInfo, settings, cancellationToken);
            }

            if (settings.EnableBookingNotifications)
            {
                var notificationMessage = BuildCancellationNotificationMessage(ticketInfo, settings);
                await InsertNotificationAsync(
                    connection,
                    transaction,
                    passengerId,
                    "Ticket Cancelled",
                    notificationMessage,
                    "TicketCancelled",
                    ticketInfo.TripId,
                    cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private sealed record TicketCancellationInfo(
        long BookingSeatId,
        long BookingId,
        decimal SeatPrice,
        string TicketNumber,
        string TicketStatus,
        long TripId,
        DateTime DepartureTimeUtc,
        string TripStatus,
        string Origin,
        string Destination,
        string SeatNumber);

    private sealed record CancellationPolicySettings(
        bool AllowTicketCancellation,
        int CancellationNoticeHours,
        bool AllowRefunds,
        decimal RefundFeePercent,
        bool EnableBookingNotifications);

    private static async Task<TicketCancellationInfo> LoadTicketForCancellationAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        Guid passengerId,
        long ticketId,
        CancellationToken cancellationToken)
    {
        await using var select = connection.CreateCommand();
        select.Transaction = transaction;
        select.CommandText = """
            SELECT bs.booking_seat_id, bs.booking_id, bs.seat_price,
                   tk.ticket_number, tk.ticket_status,
                   bk.trip_id, tr.departure_time, tr.trip_status,
                   r.origin, r.destination, ts.seat_number
            FROM dbo.Tickets tk WITH (UPDLOCK)
            INNER JOIN dbo.BookingSeats bs ON bs.booking_seat_id = tk.booking_seat_id
            INNER JOIN dbo.TripSeats ts ON ts.trip_seat_id = bs.trip_seat_id
            INNER JOIN dbo.Bookings bk ON bk.booking_id = bs.booking_id
            INNER JOIN dbo.Trips tr ON tr.trip_id = bk.trip_id
            INNER JOIN dbo.Routes r ON r.route_id = tr.route_id
            WHERE tk.ticket_id = @ticketId AND bk.passenger_id = @passengerId;
            """;
        select.Parameters.Add("@ticketId", SqlDbType.BigInt).Value = ticketId;
        select.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

        await using var reader = await select.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new BookingNotFoundException("That ticket was not found.");
        }

        return new TicketCancellationInfo(
            reader.GetInt64(0),
            reader.GetInt64(1),
            reader.GetDecimal(2),
            reader.GetString(3),
            reader.GetString(4),
            reader.GetInt64(5),
            DateTime.SpecifyKind(reader.GetDateTime(6), DateTimeKind.Utc),
            reader.GetString(7),
            reader.GetString(8),
            reader.GetString(9),
            reader.GetString(10));
    }

    private static async Task<CancellationPolicySettings> LoadCancellationSettingsAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        CancellationToken cancellationToken)
    {
        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            SELECT TOP (1)
                allow_ticket_cancellation,
                cancellation_notice_hours,
                allow_refunds,
                refund_fee_percent,
                enable_booking_notifications
            FROM dbo.SystemSettings
            WHERE setting_id = 1;
            """;
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new CancellationPolicySettings(true, 0, true, 0m, true);
        }

        return new CancellationPolicySettings(
            reader.GetBoolean(0),
            reader.GetInt32(1),
            reader.GetBoolean(2),
            reader.GetDecimal(3),
            reader.GetBoolean(4));
    }

    private static void ValidateCancellationAllowed(
        TicketCancellationInfo ticketInfo,
        CancellationPolicySettings settings)
    {
        if (string.Equals(ticketInfo.TicketStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            throw new BookingConflictException("This ticket is already cancelled.");
        }

        if (string.Equals(ticketInfo.TicketStatus, "Used", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(ticketInfo.TicketStatus, "Scanned", StringComparison.OrdinalIgnoreCase))
        {
            throw new BookingConflictException("A scanned or boarded ticket cannot be cancelled.");
        }

        if (!string.Equals(ticketInfo.TicketStatus, "Issued", StringComparison.OrdinalIgnoreCase))
        {
            throw new BookingConflictException("Only active issued tickets can be cancelled.");
        }

        if (!settings.AllowTicketCancellation)
        {
            throw new BookingForbiddenException("Ticket cancellation is currently disabled by system settings.");
        }

        if (string.Equals(ticketInfo.TripStatus, "Started", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(ticketInfo.TripStatus, "Completed", StringComparison.OrdinalIgnoreCase))
        {
            throw new BookingConflictException("Tickets cannot be cancelled after the trip has started or completed.");
        }

        if (settings.CancellationNoticeHours > 0 &&
            ticketInfo.DepartureTimeUtc - DateTime.UtcNow < TimeSpan.FromHours(settings.CancellationNoticeHours))
        {
            throw new BookingConflictException(
                $"Tickets must be cancelled at least {settings.CancellationNoticeHours} hour(s) before departure.");
        }
    }

    private static async Task CancelTicketAndReleaseSeatAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        long ticketId,
        TicketCancellationInfo ticketInfo,
        CancellationToken cancellationToken)
    {
        await using var update = connection.CreateCommand();
        update.Transaction = transaction;
        update.CommandText = """
            UPDATE dbo.Tickets SET ticket_status = 'Cancelled' WHERE ticket_id = @ticketId;
            UPDATE dbo.BookingSeats SET booking_seat_status = 'Cancelled' WHERE booking_seat_id = @bookingSeatId;
            UPDATE ts SET ts.seat_status = 'Available', ts.hold_expires_at = NULL
            FROM dbo.TripSeats ts
            INNER JOIN dbo.BookingSeats bs ON bs.trip_seat_id = ts.trip_seat_id
            WHERE bs.booking_seat_id = @bookingSeatId;
            """;
        update.Parameters.Add("@ticketId", SqlDbType.BigInt).Value = ticketId;
        update.Parameters.Add("@bookingSeatId", SqlDbType.BigInt).Value = ticketInfo.BookingSeatId;
        await update.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task<int> UpdateBookingAfterSeatCancelAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        TicketCancellationInfo ticketInfo,
        CancellationToken cancellationToken)
    {
        await using var countCmd = connection.CreateCommand();
        countCmd.Transaction = transaction;
        countCmd.CommandText = """
            SELECT COUNT(*) FROM dbo.BookingSeats
            WHERE booking_id = @bookingId AND booking_seat_status IN ('Reserved', 'Confirmed');
            """;
        countCmd.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = ticketInfo.BookingId;
        var remainingSeats = Convert.ToInt32(await countCmd.ExecuteScalarAsync(cancellationToken));

        await using var bookingUpdate = connection.CreateCommand();
        bookingUpdate.Transaction = transaction;
        if (remainingSeats == 0)
        {
            bookingUpdate.CommandText = """
                UPDATE dbo.Bookings
                SET booking_status = 'Cancelled', updated_at = SYSUTCDATETIME()
                WHERE booking_id = @bookingId;
                """;
        }
        else
        {
            bookingUpdate.CommandText = """
                UPDATE dbo.Bookings
                SET total_amount = CASE WHEN total_amount >= @seatPrice THEN total_amount - @seatPrice ELSE 0 END,
                    updated_at = SYSUTCDATETIME()
                WHERE booking_id = @bookingId;
                """;
            bookingUpdate.Parameters.Add("@seatPrice", SqlDbType.Decimal).Value = ticketInfo.SeatPrice;
        }
        bookingUpdate.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = ticketInfo.BookingId;
        await bookingUpdate.ExecuteNonQueryAsync(cancellationToken);

        return remainingSeats;
    }

    private static (decimal PenaltyFee, decimal NetRefund, decimal AppliedFeePercent) CalculateRefundSplit(
        decimal seatPrice,
        CancellationPolicySettings settings)
    {
        if (seatPrice <= 0m)
        {
            return (0m, 0m, 0m);
        }

        var feePercent = Math.Clamp(settings.RefundFeePercent, 0m, 100m);
        var netRefund = Math.Round(seatPrice * (1m - (feePercent / 100m)), 2, MidpointRounding.AwayFromZero);
        netRefund = Math.Clamp(netRefund, 0m, seatPrice);
        var penaltyFee = seatPrice - netRefund;
        return (penaltyFee, netRefund, feePercent);
    }

    private static async Task ApplyTicketCancellationRefundAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        TicketCancellationInfo ticketInfo,
        CancellationPolicySettings settings,
        CancellationToken cancellationToken)
    {
        var (_, netRefund, _) = CalculateRefundSplit(ticketInfo.SeatPrice, settings);
        if (netRefund <= 0m)
        {
            return;
        }

        await using var findPaymentCmd = connection.CreateCommand();
        findPaymentCmd.Transaction = transaction;
        findPaymentCmd.CommandText = """
            SELECT TOP (1) payment_id, payment_provider, amount, currency
            FROM dbo.Payments WITH (UPDLOCK)
            WHERE booking_id = @bookingId AND payment_status = 'Successful'
            ORDER BY payment_id DESC;
            """;
        findPaymentCmd.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = ticketInfo.BookingId;

        long paymentId;
        string provider;
        decimal paymentAmount;
        string currency;
        await using (var reader = await findPaymentCmd.ExecuteReaderAsync(cancellationToken))
        {
            if (!await reader.ReadAsync(cancellationToken))
            {
                return;
            }
            paymentId = reader.GetInt64(0);
            provider = reader.GetString(1);
            paymentAmount = reader.GetDecimal(2);
            currency = reader.GetString(3);
        }

        var refundToRecord = Math.Min(paymentAmount, netRefund);
        if (refundToRecord <= 0m)
        {
            return;
        }

        if (paymentAmount <= refundToRecord)
        {
            await using var markRefundCmd = connection.CreateCommand();
            markRefundCmd.Transaction = transaction;
            markRefundCmd.CommandText = """
                UPDATE dbo.Payments
                SET payment_status = 'Refunded'
                WHERE payment_id = @paymentId;
                """;
            markRefundCmd.Parameters.Add("@paymentId", SqlDbType.BigInt).Value = paymentId;
            await markRefundCmd.ExecuteNonQueryAsync(cancellationToken);
            return;
        }

        // Keep penalty fee (and any remaining active seats) on the 'Successful' row,
        // and record the net refund amount in a dedicated 'Refunded' row.
        await using var splitPaymentCmd = connection.CreateCommand();
        splitPaymentCmd.Transaction = transaction;
        splitPaymentCmd.CommandText = """
            UPDATE dbo.Payments
            SET amount = amount - @refundAmount
            WHERE payment_id = @paymentId;

            INSERT INTO dbo.Payments
                (booking_id, payment_provider, transaction_reference, amount, currency, payment_status, paid_at, created_at)
            VALUES
                (@bookingId, @provider, @txRef, @refundAmount, @currency, 'Refunded', SYSUTCDATETIME(), SYSUTCDATETIME());
            """;
        splitPaymentCmd.Parameters.Add("@refundAmount", SqlDbType.Decimal).Value = refundToRecord;
        splitPaymentCmd.Parameters.Add("@paymentId", SqlDbType.BigInt).Value = paymentId;
        splitPaymentCmd.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = ticketInfo.BookingId;
        splitPaymentCmd.Parameters.Add("@provider", SqlDbType.VarChar, 30).Value = provider;
        splitPaymentCmd.Parameters.Add("@txRef", SqlDbType.VarChar, 100).Value = $"REF-{Guid.NewGuid():N}"[..16];
        splitPaymentCmd.Parameters.Add("@currency", SqlDbType.VarChar, 10).Value = currency;
        await splitPaymentCmd.ExecuteNonQueryAsync(cancellationToken);
    }

    private static string BuildCancellationNotificationMessage(
        TicketCancellationInfo ticketInfo,
        CancellationPolicySettings settings)
    {
        var baseText =
            $"Ticket {ticketInfo.TicketNumber} (Seat {ticketInfo.SeatNumber}, {ticketInfo.Origin} to {ticketInfo.Destination}) was cancelled and the seat was released.";
        if (!settings.AllowRefunds)
        {
            return $"{baseText} Refunds are currently disabled by system policy.";
        }

        var (penaltyFee, netRefund, feePercent) = CalculateRefundSplit(ticketInfo.SeatPrice, settings);
        if (netRefund <= 0m)
        {
            return $"{baseText} A {feePercent:0.##}% cancellation fee applies, so no refund is due.";
        }

        if (feePercent > 0m)
        {
            return $"{baseText} Refund of ETB {netRefund:F2} (after {feePercent:0.##}% / ETB {penaltyFee:F2} fee) has been marked as Refunded.";
        }

        return $"{baseText} Payment of ETB {netRefund:F2} has been marked as Refunded.";
    }
}
