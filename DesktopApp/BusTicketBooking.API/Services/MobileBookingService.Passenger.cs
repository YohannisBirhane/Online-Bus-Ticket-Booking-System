using System.Data;
using BusTicketBooking.API.DTOs;
using Microsoft.Data.SqlClient;

namespace BusTicketBooking.API.Services;

public sealed partial class MobileBookingService
{
    public async Task<IReadOnlyList<PassengerTripResponse>> GetPassengerTripsAsync(
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await ExpirePendingReservationsAsync(connection, null, cancellationToken);

        var trips = new List<PassengerTripResponse>();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.trip_id, t.route_id, r.origin, r.destination, COALESCE(b.bus_name, 'Bus ' + b.plate_number), bl.level_name,
                   b.seat_capacity, t.departure_time, t.expected_arrival, da.price_per_seat,
                   (
                       SELECT COUNT(*) FROM dbo.TripSeats ts
                       WHERE ts.trip_id = t.trip_id AND ts.seat_status = 'Available'
                   ) AS seats_available,
                   COALESCE((
                       SELECT STRING_AGG(ts.seat_number, ',')
                       FROM dbo.TripSeats ts
                       WHERE ts.trip_id = t.trip_id AND ts.seat_status IN ('Held', 'Booked')
                   ), '') AS occupied_seats,
                   du.full_name, du.phone_number
            FROM dbo.Trips t
            INNER JOIN dbo.Routes r ON r.route_id = t.route_id
            INNER JOIN dbo.Buses b ON b.bus_id = t.bus_id
            INNER JOIN dbo.BusLevels bl ON bl.bus_level_id = b.bus_level_id
            INNER JOIN dbo.DriverAssignments da ON da.driver_id = t.driver_id AND da.bus_id = t.bus_id AND da.route_id = t.route_id
            INNER JOIN dbo.Drivers d ON d.driver_id = t.driver_id
            INNER JOIN dbo.Users du ON du.user_id = d.user_id
            WHERE t.trip_status = 'Scheduled'
            ORDER BY t.departure_time;
            """;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var occupiedStr = reader.GetString(11);
            trips.Add(new PassengerTripResponse(
                reader.GetInt64(0).ToString(),
                reader.GetInt64(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetInt32(6),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(7), DateTimeKind.Utc)),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(8), DateTimeKind.Utc)),
                reader.GetDecimal(9),
                reader.GetInt32(10),
                string.IsNullOrEmpty(occupiedStr)
                    ? Array.Empty<int>()
                    : occupiedStr.Split(',').Select(int.Parse).ToArray(),
                reader.GetString(12),
                reader.GetString(13)));
        }

        return trips;
    }

    public async Task<ReservationResponse> ReserveSeatAsync(
        Guid passengerId,
        long tripId,
        int seatNumber,
        CancellationToken cancellationToken)
    {
        var batch = await ReserveSeatsBatchAsync(passengerId, tripId, new[] { seatNumber }, cancellationToken);
        return batch.Reservations.Single();
    }

    public async Task<BatchReservationResponse> ReserveSeatsBatchAsync(
        Guid passengerId,
        long tripId,
        IReadOnlyList<int> seatNumbers,
        CancellationToken cancellationToken)
    {
        var distinctSeats = seatNumbers?
            .Distinct()
            .ToList() ?? [];
        if (distinctSeats.Count == 0)
        {
            throw new ArgumentException("Select at least one seat.");
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        var reservedUntil = DateTime.UtcNow.Add(SeatHoldDuration);
        decimal pricePerSeat;
        string plateNumber;

        try
        {
            await ExpirePendingReservationsAsync(connection, transaction, cancellationToken);

            await using var tripCommand = connection.CreateCommand();
            tripCommand.Transaction = transaction;
            tripCommand.CommandText = """
                SELECT da.price_per_seat, b.plate_number
                FROM dbo.Trips t WITH (UPDLOCK)
                INNER JOIN dbo.Buses b ON b.bus_id = t.bus_id
                INNER JOIN dbo.DriverAssignments da ON da.driver_id = t.driver_id AND da.bus_id = t.bus_id AND da.route_id = t.route_id
                WHERE t.trip_id = @tripId AND t.trip_status = 'Scheduled';
                """;
            tripCommand.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
            await using (var reader = await tripCommand.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new BookingNotFoundException("That active trip is no longer available.");
                }
                pricePerSeat = reader.GetDecimal(0);
                plateNumber = reader.GetString(1);
            }

            var tripSeatIds = new List<(long TripSeatId, int SeatNumber)>();

            foreach (var seatNumber in distinctSeats)
            {
                await using var seatCommand = connection.CreateCommand();
                seatCommand.Transaction = transaction;
                seatCommand.CommandText = """
                    SELECT trip_seat_id, seat_status
                    FROM dbo.TripSeats WITH (UPDLOCK)
                    WHERE trip_id = @tripId AND seat_number = @seatNumber;
                    """;
                seatCommand.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                seatCommand.Parameters.Add("@seatNumber", SqlDbType.VarChar, 10).Value = seatNumber.ToString();

                long tripSeatId;
                string seatStatus;
                await using (var reader = await seatCommand.ExecuteReaderAsync(cancellationToken))
                {
                    if (!await reader.ReadAsync(cancellationToken))
                    {
                        throw new ArgumentException($"Seat number {seatNumber} does not exist on this trip.");
                    }
                    tripSeatId = reader.GetInt64(0);
                    seatStatus = reader.GetString(1);
                }

                if (seatStatus != "Available")
                {
                    throw new BookingConflictException($"Seat {seatNumber} is currently reserved or booked by another passenger.");
                }

                tripSeatIds.Add((tripSeatId, seatNumber));
            }

            foreach (var (tripSeatId, _) in tripSeatIds)
            {
                await using var updateSeat = connection.CreateCommand();
                updateSeat.Transaction = transaction;
                updateSeat.CommandText = """
                    UPDATE dbo.TripSeats
                    SET seat_status = 'Held', hold_expires_at = @reservedUntil
                    WHERE trip_seat_id = @tripSeatId;
                    """;
                updateSeat.Parameters.Add("@tripSeatId", SqlDbType.BigInt).Value = tripSeatId;
                updateSeat.Parameters.Add("@reservedUntil", SqlDbType.DateTime2).Value = reservedUntil;
                await updateSeat.ExecuteNonQueryAsync(cancellationToken);
            }

            var bookingRef = $"BK-{Guid.NewGuid():N}".Substring(0, 12).ToUpperInvariant();
            var totalAmount = pricePerSeat * distinctSeats.Count;

            await using var insertBooking = connection.CreateCommand();
            insertBooking.Transaction = transaction;
            insertBooking.CommandText = """
                INSERT INTO dbo.Bookings
                    (booking_reference, passenger_id, trip_id, booking_status, total_amount, booked_at)
                VALUES
                    (@ref, @passengerId, @tripId, 'Pending', @amount, SYSUTCDATETIME());
                SELECT SCOPE_IDENTITY();
                """;
            insertBooking.Parameters.Add("@ref", SqlDbType.VarChar, 30).Value = bookingRef;
            insertBooking.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;
            insertBooking.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
            insertBooking.Parameters.Add("@amount", SqlDbType.Decimal).Value = totalAmount;
            var bookingId = Convert.ToInt64(await insertBooking.ExecuteScalarAsync(cancellationToken));

            foreach (var (tripSeatId, _) in tripSeatIds)
            {
                await using var insertBookingSeat = connection.CreateCommand();
                insertBookingSeat.Transaction = transaction;
                insertBookingSeat.CommandText = """
                    INSERT INTO dbo.BookingSeats (booking_id, trip_seat_id, seat_price, booking_seat_status, created_at)
                    VALUES (@bookingId, @tripSeatId, @price, 'Reserved', SYSUTCDATETIME());
                    """;
                insertBookingSeat.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                insertBookingSeat.Parameters.Add("@tripSeatId", SqlDbType.BigInt).Value = tripSeatId;
                insertBookingSeat.Parameters.Add("@price", SqlDbType.Decimal).Value = pricePerSeat;
                await insertBookingSeat.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);

            var reservations = distinctSeats.Select(s => new ReservationResponse(
                bookingId.ToString(),
                tripId.ToString(),
                s,
                pricePerSeat,
                "PendingPayment",
                new DateTimeOffset(DateTime.SpecifyKind(reservedUntil, DateTimeKind.Utc)),
                null,
                plateNumber)).ToList();

            return new BatchReservationResponse(
                tripId.ToString(),
                reservations,
                totalAmount,
                "PendingPayment",
                new DateTimeOffset(DateTime.SpecifyKind(reservedUntil, DateTimeKind.Utc)),
                plateNumber);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<ReservationResponse> SimulatePaymentAsync(
        Guid passengerId,
        long bookingId,
        bool succeeded,
        CancellationToken cancellationToken)
    {
        var batch = await SimulatePaymentBatchAsync(passengerId, new[] { bookingId.ToString() }, succeeded, cancellationToken);
        return batch.Reservations.Single();
    }
}
