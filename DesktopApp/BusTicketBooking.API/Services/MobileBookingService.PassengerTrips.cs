using System.Data;
using BusBooking.Api.Contracts;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed partial class MobileBookingService
{
    public async Task<IReadOnlyList<PassengerTripResponse>> GetPassengerTripsAsync(
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await ExpirePendingReservationsAsync(connection, null, cancellationToken);

        var trips = new List<PassengerTripResponse>();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.trip_id, r.origin, r.destination, b.bus_name, b.bus_level,
                   b.seat_capacity, t.departure_time, t.fare,
                   b.seat_capacity - (
                       SELECT COUNT(*) FROM dbo.SeatOccupancies o WHERE o.trip_id = t.trip_id
                   ) AS seats_available,
                   COALESCE((
                       SELECT STRING_AGG(CONVERT(varchar(10), o.seat_number), ',')
                       FROM dbo.SeatOccupancies o WHERE o.trip_id = t.trip_id
                   ), '') AS occupied_seats,
                   d.full_name, d.phone_number
            FROM dbo.Trips t
            INNER JOIN dbo.Routes r ON r.route_id = t.route_id
            INNER JOIN dbo.Buses b ON b.bus_id = t.bus_id
            INNER JOIN dbo.Users d ON d.user_id = t.driver_id
            WHERE t.status = 'Scheduled' AND t.departure_time > SYSUTCDATETIME()
            ORDER BY t.departure_time;
            """;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            trips.Add(new PassengerTripResponse(
                reader.GetGuid(0).ToString(),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetInt32(5),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(6), DateTimeKind.Utc)),
                reader.GetDecimal(7),
                reader.GetInt32(8),
                reader.GetString(9).Length == 0
                    ? Array.Empty<int>()
                    : reader.GetString(9).Split(',').Select(int.Parse).ToArray(),
                reader.GetString(10),
                reader.GetString(11)));
        }

        return trips;
    }

    public async Task<ReservationResponse> ReserveSeatAsync(
        Guid passengerId,
        Guid tripId,
        int seatNumber,
        CancellationToken cancellationToken)
    {
        if (seatNumber < 1)
        {
            throw new ArgumentException("Choose a valid seat number.");
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        var reservationId = Guid.NewGuid();
        var reservedUntil = DateTime.UtcNow.Add(SeatHoldDuration);
        try
        {
            await ExpirePendingReservationsAsync(connection, transaction, cancellationToken);

            await using var tripCommand = connection.CreateCommand();
            tripCommand.Transaction = transaction;
            tripCommand.CommandText = """
                SELECT b.seat_capacity
                FROM dbo.Trips t WITH (UPDLOCK, HOLDLOCK)
                INNER JOIN dbo.Buses b ON b.bus_id = t.bus_id
                WHERE t.trip_id = @tripId
                  AND t.status = 'Scheduled'
                  AND t.departure_time > SYSUTCDATETIME();
                """;
            tripCommand.Parameters.Add("@tripId", SqlDbType.UniqueIdentifier).Value = tripId;
            var capacityValue = await tripCommand.ExecuteScalarAsync(cancellationToken);
            if (capacityValue is null)
            {
                throw new BookingNotFoundException("That active trip is no longer available.");
            }

            if (seatNumber > Convert.ToInt32(capacityValue))
            {
                throw new ArgumentException("That seat number is not on this bus.");
            }

            await using var reservation = connection.CreateCommand();
            reservation.Transaction = transaction;
            reservation.CommandText = """
                INSERT INTO dbo.SeatReservations
                    (reservation_id, trip_id, passenger_id, seat_number, status, reserved_until)
                VALUES
                    (@reservationId, @tripId, @passengerId, @seatNumber,
                     'PendingPayment', @reservedUntil);
                INSERT INTO dbo.SeatOccupancies
                    (trip_id, seat_number, reservation_id, occupancy_status, reserved_until)
                VALUES
                    (@tripId, @seatNumber, @reservationId, 'Held', @reservedUntil);
                """;
            reservation.Parameters.Add("@reservationId", SqlDbType.UniqueIdentifier).Value = reservationId;
            reservation.Parameters.Add("@tripId", SqlDbType.UniqueIdentifier).Value = tripId;
            reservation.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;
            reservation.Parameters.Add("@seatNumber", SqlDbType.Int).Value = seatNumber;
            reservation.Parameters.Add("@reservedUntil", SqlDbType.DateTime2).Value = reservedUntil;
            await reservation.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            await transaction.RollbackAsync(cancellationToken);
            throw new BookingConflictException("That seat has already been taken. Choose another seat.");
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return new ReservationResponse(
            reservationId.ToString(),
            tripId.ToString(),
            seatNumber,
            "PendingPayment",
            new DateTimeOffset(DateTime.SpecifyKind(reservedUntil, DateTimeKind.Utc)),
            null);
    }
}
