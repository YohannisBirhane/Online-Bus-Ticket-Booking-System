using System.Data;
using BusTicketBooking.API.DTOs;
using Microsoft.Data.SqlClient;

namespace BusTicketBooking.API.Services;

public sealed partial class MobileBookingService
{
    public async Task<TicketVerificationResponse> VerifyTicketAsync(
        Guid userId,
        VerifyTicketMobileRequest request,
        CancellationToken cancellationToken)
    {
        var ticketCode = request.TicketNumber?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(ticketCode))
        {
            return new TicketVerificationResponse(false, "INVALID", "Ticket code is required.", string.Empty);
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            await using var cmd = connection.CreateCommand();
            cmd.Transaction = transaction;
            cmd.CommandText = """
                SELECT tk.ticket_id, tk.ticket_number, tk.ticket_status, u.full_name,
                       ts.seat_number, bk.trip_id, bk.booking_status, tr.trip_status
                FROM dbo.Tickets tk WITH (UPDLOCK)
                INNER JOIN dbo.BookingSeats bs ON bs.booking_seat_id = tk.booking_seat_id
                INNER JOIN dbo.TripSeats ts ON ts.trip_seat_id = bs.trip_seat_id
                INNER JOIN dbo.Bookings bk ON bk.booking_id = bs.booking_id
                INNER JOIN dbo.Trips tr ON tr.trip_id = bk.trip_id
                INNER JOIN dbo.Users u ON u.user_id = bk.passenger_id
                WHERE tk.ticket_number = @code OR CAST(tk.qr_code_token AS varchar(36)) = @code;
                """;
            cmd.Parameters.Add("@code", SqlDbType.VarChar, 100).Value = ticketCode;

            long ticketId;
            string ticketNumber;
            string ticketStatus;
            string passengerName;
            int? seatNumber;
            long ticketTripId;
            string bookingStatus;
            string tripStatus;

            await using (var reader = await cmd.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    return new TicketVerificationResponse(false, "INVALID", "Ticket ID not found. Make sure it matches a valid issued ticket.", ticketCode);
                }

                ticketId = reader.GetInt64(0);
                ticketNumber = reader.GetString(1);
                ticketStatus = reader.GetString(2);
                passengerName = reader.GetString(3);
                seatNumber = int.TryParse(reader.GetString(4), out var parsedSeat) ? parsedSeat : null;
                ticketTripId = reader.GetInt64(5);
                bookingStatus = reader.GetString(6);
                tripStatus = reader.GetString(7);
            }

            if (long.TryParse(request.TripId, out var requestedTripId) && requestedTripId != ticketTripId)
            {
                return new TicketVerificationResponse(
                    false,
                    "WRONG_TRIP",
                    "This ticket belongs to a different trip schedule.",
                    ticketNumber,
                    passengerName,
                    seatNumber,
                    ticketTripId.ToString());
            }

            if (string.Equals(ticketStatus, "Cancelled", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ticketStatus, "Expired", StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(bookingStatus, "Confirmed", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(tripStatus, "Cancelled", StringComparison.OrdinalIgnoreCase))
            {
                return new TicketVerificationResponse(
                    false,
                    "INVALID",
                    "Ticket code is invalid, unpaid, or cancelled.",
                    ticketNumber,
                    passengerName,
                    seatNumber,
                    ticketTripId.ToString());
            }

            if (string.Equals(ticketStatus, "Used", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(ticketStatus, "Scanned", StringComparison.OrdinalIgnoreCase))
            {
                return new TicketVerificationResponse(
                    false,
                    "ALREADY_BOARDED",
                    "This ticket has already been scanned! Passenger cannot enter again with the same Ticket ID.",
                    ticketNumber,
                    passengerName,
                    seatNumber,
                    ticketTripId.ToString(),
                    AlreadyBoarded: true);
            }

            await using var updateCmd = connection.CreateCommand();
            updateCmd.Transaction = transaction;
            updateCmd.CommandText = """
                UPDATE dbo.Tickets
                SET ticket_status = 'Scanned', used_at = COALESCE(used_at, SYSUTCDATETIME())
                WHERE ticket_id = @ticketId;

                IF NOT EXISTS (SELECT 1 FROM dbo.TicketScans WHERE ticket_id = @ticketId AND scan_result = 'Valid')
                    INSERT INTO dbo.TicketScans (ticket_id, scanned_by, scan_result, scanned_at)
                    VALUES (@ticketId, @scannedBy, 'Valid', SYSUTCDATETIME());
                """;
            updateCmd.Parameters.Add("@ticketId", SqlDbType.BigInt).Value = ticketId;
            updateCmd.Parameters.Add("@scannedBy", SqlDbType.UniqueIdentifier).Value = userId;
            await updateCmd.ExecuteNonQueryAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return new TicketVerificationResponse(
                true,
                "VALID",
                "Ticket is valid! Ticket status is now Scanned. Passenger can enter.",
                ticketNumber,
                passengerName,
                seatNumber,
                ticketTripId.ToString(),
                AlreadyBoarded: false);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<DriverTripResponse> UpdateTripStatusAsync(
        Guid userId,
        long tripId,
        UpdateTripStatusMobileRequest request,
        CancellationToken cancellationToken)
    {
        var rawStatus = request.Status?.Trim() ?? string.Empty;
        var normalizedStatus = rawStatus.ToLowerInvariant() switch
        {
            "scheduled" => "Scheduled",
            "boarding" => "Boarding",
            "started" or "on route" or "onroute" => "Started",
            "delayed" => "Delayed",
            "completed" => "Completed",
            _ => throw new ArgumentException("Unsupported trip status.")
        };

        await using var connection = await OpenConnectionAsync(cancellationToken);
        var driverId = await GetDriverIdAsync(connection, userId, cancellationToken);

        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        long routeId;
        try
        {
            await using var selectCmd = connection.CreateCommand();
            selectCmd.Transaction = transaction;
            selectCmd.CommandText = "SELECT route_id FROM dbo.Trips WITH (UPDLOCK) WHERE trip_id = @tripId AND driver_id = @driverId;";
            selectCmd.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
            selectCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            var result = await selectCmd.ExecuteScalarAsync(cancellationToken);
            if (result is null or DBNull)
            {
                throw new BookingNotFoundException("That trip was not found for this driver.");
            }
            routeId = Convert.ToInt64(result);

            await using var updateCmd = connection.CreateCommand();
            updateCmd.Transaction = transaction;
            updateCmd.CommandText = """
                UPDATE dbo.Trips
                SET trip_status = @status,
                    actual_departure = CASE WHEN @status = 'Started' AND actual_departure IS NULL THEN SYSUTCDATETIME() ELSE actual_departure END,
                    actual_arrival = CASE WHEN @status = 'Completed' AND actual_arrival IS NULL THEN SYSUTCDATETIME() ELSE actual_arrival END,
                    updated_at = SYSUTCDATETIME()
                WHERE trip_id = @tripId AND driver_id = @driverId;
                """;
            updateCmd.Parameters.Add("@status", SqlDbType.VarChar, 20).Value = normalizedStatus;
            updateCmd.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
            updateCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            await updateCmd.ExecuteNonQueryAsync(cancellationToken);

            if (normalizedStatus == "Completed")
            {
                await CompleteDriverLineupAsync(connection, transaction, driverId, routeId, cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        var dashboard = await GetDriverDashboardAsync(userId, cancellationToken);
        var updated = dashboard.Trips.Single(t => t.TripId == tripId.ToString());
        return string.IsNullOrWhiteSpace(request.DelayReason)
            ? updated
            : updated with { DelayReason = request.DelayReason.Trim() };
    }
}
