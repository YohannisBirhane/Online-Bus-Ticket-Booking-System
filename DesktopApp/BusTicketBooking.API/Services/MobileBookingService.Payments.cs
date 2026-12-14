using System.Data;
using BusBooking.Api.Contracts;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed partial class MobileBookingService
{
    public async Task<ReservationResponse> SimulatePaymentAsync(
        Guid passengerId,
        Guid reservationId,
        bool succeeded,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            await using var select = connection.CreateCommand();
            select.Transaction = transaction;
            select.CommandText = """
                SELECT trip_id, seat_number, status, reserved_until
                FROM dbo.SeatReservations WITH (UPDLOCK, HOLDLOCK)
                WHERE reservation_id = @reservationId AND passenger_id = @passengerId;
                """;
            select.Parameters.Add("@reservationId", SqlDbType.UniqueIdentifier).Value = reservationId;
            select.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

            Guid tripId;
            int seatNumber;
            string status;
            DateTime? reservedUntil;
            await using (var reader = await select.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new BookingNotFoundException("That seat reservation was not found.");
                }

                tripId = reader.GetGuid(0);
                seatNumber = reader.GetInt32(1);
                status = reader.GetString(2);
                reservedUntil = reader.IsDBNull(3) ? null : reader.GetDateTime(3);
            }

            if (status != "PendingPayment")
            {
                throw new BookingConflictException("This reservation is no longer awaiting payment.");
            }

            var expired = reservedUntil is null || reservedUntil <= DateTime.UtcNow;
            var finalStatus = expired ? "Expired" : succeeded ? "Paid" : "Cancelled";
            await using (var update = connection.CreateCommand())
            {
                update.Transaction = transaction;
                update.CommandText = """
                    UPDATE dbo.SeatReservations
                    SET status = @status, reserved_until = NULL, updated_at = SYSUTCDATETIME()
                    WHERE reservation_id = @reservationId;
                    """;
                update.Parameters.Add("@status", SqlDbType.VarChar, 20).Value = finalStatus;
                update.Parameters.Add("@reservationId", SqlDbType.UniqueIdentifier).Value = reservationId;
                await update.ExecuteNonQueryAsync(cancellationToken);
            }

            string? ticketNumber = null;
            if (finalStatus == "Paid")
            {
                ticketNumber = $"DB-{Guid.NewGuid():N}".Substring(0, 15).ToUpperInvariant();
                await using var sellSeat = connection.CreateCommand();
                sellSeat.Transaction = transaction;
                sellSeat.CommandText = """
                    UPDATE dbo.SeatOccupancies
                    SET occupancy_status = 'Sold', reserved_until = NULL
                    WHERE reservation_id = @reservationId;
                    INSERT INTO dbo.Tickets (ticket_id, reservation_id, ticket_number)
                    VALUES (@ticketId, @reservationId, @ticketNumber);
                    """;
                sellSeat.Parameters.Add("@reservationId", SqlDbType.UniqueIdentifier).Value = reservationId;
                sellSeat.Parameters.Add("@ticketId", SqlDbType.UniqueIdentifier).Value = Guid.NewGuid();
                sellSeat.Parameters.Add("@ticketNumber", SqlDbType.VarChar, 40).Value = ticketNumber;
                await sellSeat.ExecuteNonQueryAsync(cancellationToken);
            }
            else
            {
                await using var releaseSeat = connection.CreateCommand();
                releaseSeat.Transaction = transaction;
                releaseSeat.CommandText =
                    "DELETE FROM dbo.SeatOccupancies WHERE reservation_id = @reservationId;";
                releaseSeat.Parameters.Add("@reservationId", SqlDbType.UniqueIdentifier).Value = reservationId;
                await releaseSeat.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return new ReservationResponse(
                reservationId.ToString(),
                tripId.ToString(),
                seatNumber,
                finalStatus,
                null,
                ticketNumber);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
