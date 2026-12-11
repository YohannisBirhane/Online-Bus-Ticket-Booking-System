using System.Data;
using BusBooking.Api.Contracts;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed class PassengerBookingService(string connectionString)
{
    public async Task<IReadOnlyList<PassengerRouteSummary>> GetRoutesAsync(
        Guid passengerId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await EnsurePassengerAsync(connection, null, passengerId, cancellationToken);

        var routes = new List<PassengerRouteSummary>();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT DISTINCT r.route_id, r.route_name, r.origin, r.destination,
                   r.distance_km, r.estimated_duration_minutes
            FROM dbo.Routes AS r
            INNER JOIN dbo.Trips AS t ON t.route_id = r.route_id
            WHERE t.trip_status = 'Scheduled'
              AND t.departure_time > SYSUTCDATETIME()
            ORDER BY r.origin, r.destination;
            """;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            routes.Add(new PassengerRouteSummary(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.IsDBNull(4) ? null : reader.GetDecimal(4),
                reader.IsDBNull(5) ? null : reader.GetInt32(5)));
        }

        return routes;
    }

    public async Task<IReadOnlyList<PassengerTripSummary>> SearchTripsAsync(
        Guid passengerId,
        long? routeId,
        string? query,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            await EnsurePassengerAsync(connection, transaction, passengerId, cancellationToken);
            await ExpireExpiredHoldsAsync(connection, transaction, cancellationToken);

            var cleanQuery = string.IsNullOrWhiteSpace(query) ? null : $"%{query.Trim()}%";
            var trips = new List<PassengerTripSummary>();
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                SELECT t.trip_id, r.route_name, r.origin, r.destination,
                       t.departure_time, t.expected_arrival,
                       COALESCE(b.bus_name, b.plate_number) AS bus_name,
                       b.plate_number,
                       bl.level_name,
                       b.seat_capacity,
                       SUM(CASE WHEN ts.seat_status = 'Available' THEN 1 ELSE 0 END) AS seats_available,
                       SUM(CASE WHEN ts.seat_status = 'Held' AND ts.hold_expires_at > SYSUTCDATETIME() THEN 1 ELSE 0 END) AS seats_held,
                       da.price_per_seat,
                       driverUser.full_name,
                       COALESCE((SELECT AVG(CAST(f.rating AS float)) FROM dbo.Feedback AS f WHERE f.trip_id = t.trip_id), 0) AS avg_rating,
                       (SELECT COUNT(*) FROM dbo.Feedback AS f WHERE f.trip_id = t.trip_id) AS feedback_count
                FROM dbo.Trips AS t
                INNER JOIN dbo.DriverAssignments AS da
                    ON da.driver_id = t.driver_id
                   AND da.bus_id = t.bus_id
                   AND da.route_id = t.route_id
                INNER JOIN dbo.Buses AS b ON b.bus_id = t.bus_id
                INNER JOIN dbo.BusLevels AS bl ON bl.bus_level_id = b.bus_level_id
                INNER JOIN dbo.Routes AS r ON r.route_id = t.route_id
                INNER JOIN dbo.Drivers AS driver ON driver.driver_id = t.driver_id
                INNER JOIN dbo.Users AS driverUser ON driverUser.user_id = driver.user_id
                INNER JOIN dbo.TripSeats AS ts ON ts.trip_id = t.trip_id
                WHERE t.trip_status = 'Scheduled'
                  AND t.departure_time > SYSUTCDATETIME()
                  AND (@routeId IS NULL OR t.route_id = @routeId)
                  AND (@query IS NULL OR r.origin LIKE @query OR r.destination LIKE @query OR r.route_name LIKE @query)
                GROUP BY t.trip_id, r.route_name, r.origin, r.destination,
                         t.departure_time, t.expected_arrival, b.bus_name, b.plate_number,
                         bl.level_name, b.seat_capacity, da.price_per_seat, driverUser.full_name
                HAVING SUM(CASE WHEN ts.seat_status = 'Available' THEN 1 ELSE 0 END) > 0
                ORDER BY t.departure_time, r.destination;
                """;
            command.Parameters.Add("@routeId", SqlDbType.BigInt).Value =
                routeId is null ? DBNull.Value : routeId.Value;
            command.Parameters.Add("@query", SqlDbType.NVarChar, 200).Value =
                (object?)cleanQuery ?? DBNull.Value;

            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                while (await reader.ReadAsync(cancellationToken))
                {
                    trips.Add(new PassengerTripSummary(
                        reader.GetInt64(0),
                        reader.GetString(1),
                        reader.GetString(2),
                        reader.GetString(3),
                        DateTime.SpecifyKind(reader.GetDateTime(4), DateTimeKind.Utc),
                        DateTime.SpecifyKind(reader.GetDateTime(5), DateTimeKind.Utc),
                        reader.GetString(6),
                        reader.GetString(7),
                        reader.GetString(8),
                        reader.GetInt32(9),
                        reader.GetInt32(10),
                        reader.GetInt32(11),
                        reader.GetDecimal(12),
                        reader.GetString(13),
                        Math.Round(reader.GetDouble(14), 1),
                        reader.GetInt32(15)));
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return trips;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyList<TripSeatSummary>> GetTripSeatsAsync(
        Guid passengerId,
        long tripId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            await EnsurePassengerAsync(connection, transaction, passengerId, cancellationToken);
            await ExpireExpiredHoldsAsync(connection, transaction, cancellationToken);

            var seats = new List<TripSeatSummary>();
            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = """
                    SELECT ts.trip_seat_id, ts.seat_number, ts.seat_status, ts.hold_expires_at,
                           CASE WHEN EXISTS (
                               SELECT 1
                               FROM dbo.BookingSeats AS bs
                               INNER JOIN dbo.Bookings AS b ON b.booking_id = bs.booking_id
                               WHERE bs.trip_seat_id = ts.trip_seat_id
                                 AND bs.booking_seat_status = 'Reserved'
                                 AND b.booking_status = 'AwaitingPayment'
                                 AND b.passenger_id = @passengerId
                           ) THEN 1 ELSE 0 END AS held_by_user
                    FROM dbo.TripSeats AS ts
                    WHERE ts.trip_id = @tripId
                    ORDER BY TRY_CONVERT(int, ts.seat_number), ts.seat_number;
                    """;
                command.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                command.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    seats.Add(new TripSeatSummary(
                        reader.GetInt64(0),
                        reader.GetString(1),
                        reader.GetString(2),
                        reader.IsDBNull(3)
                            ? null
                            : DateTime.SpecifyKind(reader.GetDateTime(3), DateTimeKind.Utc),
                        reader.GetInt32(4) == 1));
                }
            }

            await transaction.CommitAsync(cancellationToken);
            return seats;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<SeatHoldResponse?> GetActiveSeatHoldAsync(
        Guid passengerId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            await EnsurePassengerAsync(connection, transaction, passengerId, cancellationToken);
            await ExpireExpiredHoldsAsync(connection, transaction, cancellationToken);

            long bookingId = 0;
            long tripId = 0;
            string origin = string.Empty;
            string destination = string.Empty;
            DateTime departureTime = default;
            string bookingReference = string.Empty;
            decimal totalAmount = 0;
            DateTime expiresAt = default;
            decimal pricePerSeat = 0;
            var seats = new List<string>();

            await using (var command = connection.CreateCommand())
            {
                command.Transaction = transaction;
                command.CommandText = """
                    SELECT b.booking_id, b.trip_id, r.origin, r.destination, t.departure_time,
                           b.booking_reference, b.total_amount, ts.hold_expires_at,
                           bs.seat_price, ts.seat_number
                    FROM dbo.Bookings AS b
                    INNER JOIN dbo.Trips AS t ON t.trip_id = b.trip_id
                    INNER JOIN dbo.Routes AS r ON r.route_id = t.route_id
                    INNER JOIN dbo.BookingSeats AS bs ON bs.booking_id = b.booking_id
                        AND bs.booking_seat_status = 'Reserved'
                    INNER JOIN dbo.TripSeats AS ts ON ts.trip_seat_id = bs.trip_seat_id
                        AND ts.seat_status = 'Held'
                        AND ts.hold_expires_at > SYSUTCDATETIME()
                    WHERE b.passenger_id = @passengerId
                      AND b.booking_status = 'AwaitingPayment'
                    ORDER BY b.booking_id DESC, TRY_CONVERT(int, ts.seat_number), ts.seat_number;
                    """;
                command.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    var rowBookingId = reader.GetInt64(0);
                    if (bookingId == 0)
                    {
                        bookingId = rowBookingId;
                        tripId = reader.GetInt64(1);
                        origin = reader.GetString(2);
                        destination = reader.GetString(3);
                        departureTime = DateTime.SpecifyKind(reader.GetDateTime(4), DateTimeKind.Utc);
                        bookingReference = reader.GetString(5);
                        totalAmount = reader.GetDecimal(6);
                        expiresAt = DateTime.SpecifyKind(reader.GetDateTime(7), DateTimeKind.Utc);
                        pricePerSeat = reader.GetDecimal(8);
                    }
                    if (rowBookingId == bookingId)
                    {
                        seats.Add(reader.GetString(9));
                    }
                }
            }

            await transaction.CommitAsync(cancellationToken);
            if (bookingId == 0 || seats.Count == 0)
            {
                return null;
            }

            return new SeatHoldResponse(
                bookingId,
                tripId,
                origin,
                destination,
                departureTime,
                bookingReference,
                expiresAt,
                seats.Count,
                string.Join(", ", seats),
                pricePerSeat,
                totalAmount);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<SeatHoldResponse> CreateSeatHoldAsync(
        Guid passengerId,
        long tripId,
        CreateSeatHoldRequest request,
        CancellationToken cancellationToken)
    {
        var requestedSeats = request.SeatNumbers?
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var targetSeatCount = requestedSeats is { Count: > 0 }
            ? requestedSeats.Count
            : request.SeatCount;

        if (targetSeatCount is < 1 or > 8)
        {
            throw new InvalidSeatCountException();
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            await EnsurePassengerAsync(connection, transaction, passengerId, cancellationToken);
            await ExpireExpiredHoldsAsync(connection, transaction, cancellationToken);

            // Prevent creating a second hold while one is already active
            await using (var activeCmd = connection.CreateCommand())
            {
                activeCmd.Transaction = transaction;
                activeCmd.CommandText = """
                    SELECT TOP (1) 1
                    FROM dbo.Bookings AS b
                    INNER JOIN dbo.BookingSeats AS bs ON bs.booking_id = b.booking_id
                        AND bs.booking_seat_status = 'Reserved'
                    INNER JOIN dbo.TripSeats AS ts ON ts.trip_seat_id = bs.trip_seat_id
                        AND ts.seat_status = 'Held'
                        AND ts.hold_expires_at > SYSUTCDATETIME()
                    WHERE b.passenger_id = @passengerId
                      AND b.booking_status = 'AwaitingPayment';
                    """;
                activeCmd.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;
                if (await activeCmd.ExecuteScalarAsync(cancellationToken) is not null)
                {
                    throw new PassengerExistingHoldException();
                }
            }

            decimal pricePerSeat;
            DateTime expiresAt;
            string origin;
            string destination;
            DateTime departureTime;
            await using (var tripCommand = connection.CreateCommand())
            {
                tripCommand.Transaction = transaction;
                tripCommand.CommandText = """
                    SELECT da.price_per_seat, DATEADD(SECOND, 60, SYSUTCDATETIME()),
                           r.origin, r.destination, t.departure_time
                    FROM dbo.Trips AS t WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.Routes AS r ON r.route_id = t.route_id
                    INNER JOIN dbo.DriverAssignments AS da
                        ON da.driver_id = t.driver_id
                       AND da.bus_id = t.bus_id
                       AND da.route_id = t.route_id
                    WHERE t.trip_id = @tripId
                      AND t.trip_status = 'Scheduled'
                      AND t.departure_time > SYSUTCDATETIME();
                    """;
                tripCommand.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                await using var reader = await tripCommand.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new PassengerTripUnavailableException();
                }

                pricePerSeat = reader.GetDecimal(0);
                expiresAt = DateTime.SpecifyKind(reader.GetDateTime(1), DateTimeKind.Utc);
                origin = reader.GetString(2);
                destination = reader.GetString(3);
                departureTime = DateTime.SpecifyKind(reader.GetDateTime(4), DateTimeKind.Utc);
            }

            var selectedSeats = new List<(long TripSeatId, string SeatNumber)>();
            if (requestedSeats is { Count: > 0 })
            {
                var paramNames = new List<string>();
                await using var seatCommand = connection.CreateCommand();
                seatCommand.Transaction = transaction;
                for (var i = 0; i < requestedSeats.Count; i++)
                {
                    var paramName = $"@seat{i}";
                    paramNames.Add(paramName);
                    seatCommand.Parameters.Add(paramName, SqlDbType.VarChar, 10).Value = requestedSeats[i];
                }
                seatCommand.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                seatCommand.CommandText = $"""
                    SELECT trip_seat_id, seat_number
                    FROM dbo.TripSeats WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
                    WHERE trip_id = @tripId
                      AND seat_status = 'Available'
                      AND seat_number IN ({string.Join(", ", paramNames)})
                    ORDER BY TRY_CONVERT(int, seat_number), seat_number;
                    """;

                await using var reader = await seatCommand.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    selectedSeats.Add((reader.GetInt64(0), reader.GetString(1)));
                }
            }
            else
            {
                await using var seatCommand = connection.CreateCommand();
                seatCommand.Transaction = transaction;
                seatCommand.CommandText = """
                    SELECT TOP (@seatCount) trip_seat_id, seat_number
                    FROM dbo.TripSeats WITH (UPDLOCK, HOLDLOCK, ROWLOCK)
                    WHERE trip_id = @tripId AND seat_status = 'Available'
                    ORDER BY TRY_CONVERT(int, seat_number), seat_number;
                    """;
                seatCommand.Parameters.Add("@seatCount", SqlDbType.Int).Value = targetSeatCount;
                seatCommand.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                await using var reader = await seatCommand.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    selectedSeats.Add((reader.GetInt64(0), reader.GetString(1)));
                }
            }

            if (selectedSeats.Count != targetSeatCount)
            {
                throw new PassengerSeatsUnavailableException();
            }

            var totalAmount = pricePerSeat * selectedSeats.Count;
            var bookingReference = $"BK{Guid.NewGuid():N}"[..28].ToUpperInvariant();
            long bookingId;
            await using (var bookingCommand = connection.CreateCommand())
            {
                bookingCommand.Transaction = transaction;
                bookingCommand.CommandText = """
                    INSERT INTO dbo.Bookings
                        (booking_reference, passenger_id, trip_id, booking_status, total_amount)
                    OUTPUT INSERTED.booking_id
                    VALUES (@reference, @passengerId, @tripId, 'AwaitingPayment', @totalAmount);
                    """;
                bookingCommand.Parameters.Add("@reference", SqlDbType.VarChar, 30).Value = bookingReference;
                bookingCommand.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;
                bookingCommand.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                AddMoneyParameter(bookingCommand, "@totalAmount", totalAmount);
                bookingId = (long)(await bookingCommand.ExecuteScalarAsync(cancellationToken)
                    ?? throw new InvalidOperationException("The booking ID was not returned."));
            }

            foreach (var seat in selectedSeats)
            {
                await using var seatUpdate = connection.CreateCommand();
                seatUpdate.Transaction = transaction;
                seatUpdate.CommandText = """
                    UPDATE dbo.TripSeats
                    SET seat_status = 'Held', hold_expires_at = @expiresAt
                    WHERE trip_seat_id = @tripSeatId AND seat_status = 'Available';
                    """;
                seatUpdate.Parameters.Add("@expiresAt", SqlDbType.DateTime2).Value = expiresAt;
                seatUpdate.Parameters.Add("@tripSeatId", SqlDbType.BigInt).Value = seat.TripSeatId;
                if (await seatUpdate.ExecuteNonQueryAsync(cancellationToken) != 1)
                {
                    throw new PassengerSeatsUnavailableException();
                }

                await using var bookingSeatCommand = connection.CreateCommand();
                bookingSeatCommand.Transaction = transaction;
                bookingSeatCommand.CommandText = """
                    INSERT INTO dbo.BookingSeats
                        (booking_id, trip_seat_id, seat_price, booking_seat_status)
                    VALUES (@bookingId, @tripSeatId, @pricePerSeat, 'Reserved');
                    """;
                bookingSeatCommand.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                bookingSeatCommand.Parameters.Add("@tripSeatId", SqlDbType.BigInt).Value = seat.TripSeatId;
                AddMoneyParameter(bookingSeatCommand, "@pricePerSeat", pricePerSeat);
                await bookingSeatCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            await using (var paymentCommand = connection.CreateCommand())
            {
                paymentCommand.Transaction = transaction;
                paymentCommand.CommandText = """
                    INSERT INTO dbo.Payments
                        (booking_id, payment_provider, amount, payment_status)
                    VALUES (@bookingId, 'SIMULATED', @amount, 'Initiated');
                    """;
                paymentCommand.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                AddMoneyParameter(paymentCommand, "@amount", totalAmount);
                await paymentCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
            return new SeatHoldResponse(
                bookingId,
                tripId,
                origin,
                destination,
                departureTime,
                bookingReference,
                expiresAt,
                selectedSeats.Count,
                string.Join(", ", selectedSeats.Select(seat => seat.SeatNumber)),
                pricePerSeat,
                totalAmount);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task CancelBookingOrHoldAsync(
        Guid passengerId,
        long bookingId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            await EnsurePassengerAsync(connection, transaction, passengerId, cancellationToken);

            string status;
            string bookingRef;
            DateTime departureTime;
            await using (var checkCmd = connection.CreateCommand())
            {
                checkCmd.Transaction = transaction;
                checkCmd.CommandText = """
                    SELECT b.booking_status, b.booking_reference, t.departure_time
                    FROM dbo.Bookings AS b WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.Trips AS t ON t.trip_id = b.trip_id
                    WHERE b.booking_id = @bookingId AND b.passenger_id = @passengerId;
                    """;
                checkCmd.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                checkCmd.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

                await using var reader = await checkCmd.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new PassengerBookingNotFoundException();
                }

                status = reader.GetString(0);
                bookingRef = reader.GetString(1);
                departureTime = DateTime.SpecifyKind(reader.GetDateTime(2), DateTimeKind.Utc);
            }

            if (status == "AwaitingPayment")
            {
                await using var cmd = connection.CreateCommand();
                cmd.Transaction = transaction;
                cmd.CommandText = """
                    UPDATE ts
                    SET ts.seat_status = 'Available', ts.hold_expires_at = NULL
                    FROM dbo.TripSeats AS ts
                    INNER JOIN dbo.BookingSeats AS bs ON bs.trip_seat_id = ts.trip_seat_id
                    WHERE bs.booking_id = @bookingId AND ts.seat_status = 'Held';

                    UPDATE dbo.BookingSeats
                    SET booking_seat_status = 'Cancelled'
                    WHERE booking_id = @bookingId AND booking_seat_status = 'Reserved';

                    UPDATE dbo.Bookings
                    SET booking_status = 'Cancelled', updated_at = SYSUTCDATETIME()
                    WHERE booking_id = @bookingId;

                    UPDATE dbo.Payments
                    SET payment_status = 'Cancelled'
                    WHERE booking_id = @bookingId AND payment_status IN ('Initiated', 'Pending');
                    """;
                cmd.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                await cmd.ExecuteNonQueryAsync(cancellationToken);
            }
            else if (status == "Confirmed")
            {
                if (departureTime <= DateTime.UtcNow)
                {
                    throw new PassengerBookingNotPayableException();
                }

                await using var cmd = connection.CreateCommand();
                cmd.Transaction = transaction;
                cmd.CommandText = """
                    UPDATE t
                    SET t.ticket_status = 'Cancelled'
                    FROM dbo.Tickets AS t
                    INNER JOIN dbo.BookingSeats AS bs ON bs.booking_seat_id = t.booking_seat_id
                    WHERE bs.booking_id = @bookingId AND t.ticket_status = 'Issued';

                    UPDATE ts
                    SET ts.seat_status = 'Available', ts.hold_expires_at = NULL
                    FROM dbo.TripSeats AS ts
                    INNER JOIN dbo.BookingSeats AS bs ON bs.trip_seat_id = ts.trip_seat_id
                    WHERE bs.booking_id = @bookingId AND ts.seat_status = 'Booked';

                    UPDATE dbo.BookingSeats
                    SET booking_seat_status = 'Cancelled'
                    WHERE booking_id = @bookingId AND booking_seat_status = 'Confirmed';

                    UPDATE dbo.Bookings
                    SET booking_status = 'Cancelled', updated_at = SYSUTCDATETIME()
                    WHERE booking_id = @bookingId;

                    UPDATE dbo.Payments
                    SET payment_status = 'Refunded'
                    WHERE booking_id = @bookingId AND payment_status = 'Successful';
                    """;
                cmd.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                await cmd.ExecuteNonQueryAsync(cancellationToken);

                await NotificationsAndFeedbackService.InsertNotificationAsync(
                    connection,
                    transaction,
                    passengerId,
                    "Booking Cancelled",
                    $"Booking {bookingRef} has been cancelled and seats released.",
                    "Cancellation",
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

    public async Task CancelTicketAsync(
        Guid passengerId,
        long ticketId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            await EnsurePassengerAsync(connection, transaction, passengerId, cancellationToken);

            long bookingId;
            long bookingSeatId;
            long tripSeatId;
            string ticketNumber;
            DateTime departureTime;
            string ticketStatus;

            await using (var cmd = connection.CreateCommand())
            {
                cmd.Transaction = transaction;
                cmd.CommandText = """
                    SELECT b.booking_id, bs.booking_seat_id, bs.trip_seat_id,
                           t.ticket_number, tr.departure_time, t.ticket_status
                    FROM dbo.Tickets AS t WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.BookingSeats AS bs ON bs.booking_seat_id = t.booking_seat_id
                    INNER JOIN dbo.Bookings AS b ON b.booking_id = bs.booking_id
                    INNER JOIN dbo.Trips AS tr ON tr.trip_id = b.trip_id
                    WHERE t.ticket_id = @ticketId AND b.passenger_id = @passengerId;
                    """;
                cmd.Parameters.Add("@ticketId", SqlDbType.BigInt).Value = ticketId;
                cmd.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

                await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new PassengerBookingNotFoundException();
                }

                bookingId = reader.GetInt64(0);
                bookingSeatId = reader.GetInt64(1);
                tripSeatId = reader.GetInt64(2);
                ticketNumber = reader.GetString(3);
                departureTime = DateTime.SpecifyKind(reader.GetDateTime(4), DateTimeKind.Utc);
                ticketStatus = reader.GetString(5);
            }

            if (ticketStatus != "Issued" || departureTime <= DateTime.UtcNow)
            {
                throw new PassengerBookingNotPayableException();
            }

            await using (var updateCmd = connection.CreateCommand())
            {
                updateCmd.Transaction = transaction;
                updateCmd.CommandText = """
                    UPDATE dbo.Tickets
                    SET ticket_status = 'Cancelled'
                    WHERE ticket_id = @ticketId;

                    UPDATE dbo.BookingSeats
                    SET booking_seat_status = 'Cancelled'
                    WHERE booking_seat_id = @bookingSeatId;

                    UPDATE dbo.TripSeats
                    SET seat_status = 'Available', hold_expires_at = NULL
                    WHERE trip_seat_id = @tripSeatId;

                    IF NOT EXISTS (
                        SELECT 1 FROM dbo.BookingSeats
                        WHERE booking_id = @bookingId AND booking_seat_status = 'Confirmed'
                    )
                    BEGIN
                        UPDATE dbo.Bookings
                        SET booking_status = 'Cancelled', updated_at = SYSUTCDATETIME()
                        WHERE booking_id = @bookingId;

                        UPDATE dbo.Payments
                        SET payment_status = 'Refunded'
                        WHERE booking_id = @bookingId AND payment_status = 'Successful';
                    END;
                    """;
                updateCmd.Parameters.Add("@ticketId", SqlDbType.BigInt).Value = ticketId;
                updateCmd.Parameters.Add("@bookingSeatId", SqlDbType.BigInt).Value = bookingSeatId;
                updateCmd.Parameters.Add("@tripSeatId", SqlDbType.BigInt).Value = tripSeatId;
                updateCmd.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                await updateCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            await NotificationsAndFeedbackService.InsertNotificationAsync(
                connection,
                transaction,
                passengerId,
                "Ticket Cancelled",
                $"Ticket {ticketNumber} was cancelled and the seat is now available.",
                "Cancellation",
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<SimulatedPaymentResponse> CompleteSimulatedPaymentAsync(
        Guid passengerId,
        long bookingId,
        string? paymentMethod,
        CancellationToken cancellationToken)
    {
        var provider = string.IsNullOrWhiteSpace(paymentMethod)
            ? "SIMULATED"
            : paymentMethod.Trim();
        if (provider.Length > 30)
        {
            provider = provider[..30];
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            await EnsurePassengerAsync(connection, transaction, passengerId, cancellationToken);
            await ExpireExpiredHoldsAsync(connection, transaction, cancellationToken);

            string bookingReference;
            decimal totalAmount;
            string bookingStatus;
            long tripId;
            await using (var bookingCommand = connection.CreateCommand())
            {
                bookingCommand.Transaction = transaction;
                bookingCommand.CommandText = """
                    SELECT booking_reference, total_amount, booking_status, trip_id
                    FROM dbo.Bookings WITH (UPDLOCK, HOLDLOCK)
                    WHERE booking_id = @bookingId AND passenger_id = @passengerId;
                    """;
                bookingCommand.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                bookingCommand.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;
                await using var reader = await bookingCommand.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new PassengerBookingNotFoundException();
                }

                bookingReference = reader.GetString(0);
                totalAmount = reader.GetDecimal(1);
                bookingStatus = reader.GetString(2);
                tripId = reader.GetInt64(3);
            }

            if (bookingStatus == "Expired")
            {
                throw new PassengerHoldExpiredException();
            }
            if (bookingStatus != "AwaitingPayment")
            {
                throw new PassengerBookingNotPayableException();
            }

            var reservedSeats = new List<(long BookingSeatId, long TripSeatId, string SeatNumber, decimal Price)>();
            await using (var seatCommand = connection.CreateCommand())
            {
                seatCommand.Transaction = transaction;
                seatCommand.CommandText = """
                    SELECT bs.booking_seat_id, ts.trip_seat_id, ts.seat_number, bs.seat_price
                    FROM dbo.BookingSeats AS bs WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.TripSeats AS ts WITH (UPDLOCK, HOLDLOCK)
                        ON ts.trip_seat_id = bs.trip_seat_id
                    WHERE bs.booking_id = @bookingId
                      AND bs.booking_seat_status = 'Reserved'
                      AND ts.trip_id = @tripId
                      AND ts.seat_status = 'Held'
                      AND ts.hold_expires_at > SYSUTCDATETIME();
                    """;
                seatCommand.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                seatCommand.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                await using var reader = await seatCommand.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    reservedSeats.Add((
                        reader.GetInt64(0),
                        reader.GetInt64(1),
                        reader.GetString(2),
                        reader.GetDecimal(3)));
                }
            }

            if (reservedSeats.Count == 0)
            {
                throw new PassengerHoldExpiredException();
            }

            await using (var bookingUpdate = connection.CreateCommand())
            {
                bookingUpdate.Transaction = transaction;
                bookingUpdate.CommandText = """
                    UPDATE dbo.Bookings
                    SET booking_status = 'Confirmed', updated_at = SYSUTCDATETIME()
                    WHERE booking_id = @bookingId AND booking_status = 'AwaitingPayment';
                    """;
                bookingUpdate.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                if (await bookingUpdate.ExecuteNonQueryAsync(cancellationToken) != 1)
                {
                    throw new PassengerBookingNotPayableException();
                }
            }

            await using (var bookingSeatUpdate = connection.CreateCommand())
            {
                bookingSeatUpdate.Transaction = transaction;
                bookingSeatUpdate.CommandText = """
                    UPDATE dbo.BookingSeats
                    SET booking_seat_status = 'Confirmed'
                    WHERE booking_id = @bookingId AND booking_seat_status = 'Reserved';
                    """;
                bookingSeatUpdate.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                if (await bookingSeatUpdate.ExecuteNonQueryAsync(cancellationToken) != reservedSeats.Count)
                {
                    throw new PassengerBookingNotPayableException();
                }
            }

            await using (var tripSeatUpdate = connection.CreateCommand())
            {
                tripSeatUpdate.Transaction = transaction;
                tripSeatUpdate.CommandText = """
                    UPDATE tripSeat
                    SET seat_status = 'Booked', hold_expires_at = NULL
                    FROM dbo.TripSeats AS tripSeat
                    INNER JOIN dbo.BookingSeats AS bookingSeat
                        ON bookingSeat.trip_seat_id = tripSeat.trip_seat_id
                    WHERE bookingSeat.booking_id = @bookingId
                      AND bookingSeat.booking_seat_status = 'Confirmed'
                      AND tripSeat.trip_id = @tripId
                      AND tripSeat.seat_status = 'Held';
                    """;
                tripSeatUpdate.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                tripSeatUpdate.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                if (await tripSeatUpdate.ExecuteNonQueryAsync(cancellationToken) != reservedSeats.Count)
                {
                    throw new PassengerBookingNotPayableException();
                }
            }

            var transactionReference = $"SIM-{Guid.NewGuid():N}".ToUpperInvariant();
            await using (var paymentUpdate = connection.CreateCommand())
            {
                paymentUpdate.Transaction = transaction;
                paymentUpdate.CommandText = """
                    UPDATE dbo.Payments
                    SET payment_status = 'Successful',
                        payment_provider = @provider,
                        transaction_reference = @transactionReference,
                        paid_at = SYSUTCDATETIME()
                    WHERE booking_id = @bookingId AND payment_status = 'Initiated';
                    """;
                paymentUpdate.Parameters.Add("@provider", SqlDbType.VarChar, 30).Value = provider;
                paymentUpdate.Parameters.Add("@transactionReference", SqlDbType.VarChar, 100).Value =
                    transactionReference;
                paymentUpdate.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                if (await paymentUpdate.ExecuteNonQueryAsync(cancellationToken) != 1)
                {
                    throw new PassengerBookingNotPayableException();
                }
            }

            var tickets = new List<PassengerTicketSummary>();
            foreach (var seat in reservedSeats)
            {
                var ticketNumber = $"TKT{Guid.NewGuid():N}"[..23].ToUpperInvariant();
                await using var ticketCommand = connection.CreateCommand();
                ticketCommand.Transaction = transaction;
                ticketCommand.CommandText = """
                    INSERT INTO dbo.Tickets (booking_seat_id, ticket_number, ticket_status)
                    OUTPUT INSERTED.ticket_id, INSERTED.qr_code_token
                    VALUES (@bookingSeatId, @ticketNumber, 'Issued');
                    """;
                ticketCommand.Parameters.Add("@bookingSeatId", SqlDbType.BigInt).Value =
                    seat.BookingSeatId;
                ticketCommand.Parameters.Add("@ticketNumber", SqlDbType.VarChar, 30).Value =
                    ticketNumber;
                await using var reader = await ticketCommand.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new InvalidOperationException("The ticket ID was not returned.");
                }

                tickets.Add(new PassengerTicketSummary(
                    reader.GetInt64(0),
                    tripId,
                    ticketNumber,
                    reader.GetGuid(1),
                    bookingReference,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    default,
                    default,
                    string.Empty,
                    string.Empty,
                    string.Empty,
                    seat.SeatNumber,
                    seat.Price,
                    "Issued"));
            }

            await PopulateTicketTripDetailsAsync(
                connection,
                transaction,
                tripId,
                tickets,
                cancellationToken);

            var firstTicket = tickets[0];
            await NotificationsAndFeedbackService.InsertNotificationAsync(
                connection,
                transaction,
                passengerId,
                "Booking Confirmed",
                $"{tickets.Count} ticket(s) issued for {firstTicket.Origin} to {firstTicket.Destination} (ETB {totalAmount:F2} via {provider}).",
                "Booking",
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return new SimulatedPaymentResponse(bookingReference, provider, totalAmount, tickets);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyList<PassengerTicketSummary>> GetTicketHistoryAsync(
        Guid passengerId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await EnsurePassengerAsync(connection, null, passengerId, cancellationToken);

        var tickets = new List<PassengerTicketSummary>();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT ticket.ticket_id, trip.trip_id, ticket.ticket_number, ticket.qr_code_token,
                   booking.booking_reference, route.route_name, route.origin,
                   route.destination, trip.departure_time, trip.expected_arrival,
                   COALESCE(bus.bus_name, bus.plate_number), bus.plate_number,
                   level.level_name, tripSeat.seat_number, bookingSeat.seat_price,
                   ticket.ticket_status
            FROM dbo.Bookings AS booking
            INNER JOIN dbo.BookingSeats AS bookingSeat
                ON bookingSeat.booking_id = booking.booking_id
            INNER JOIN dbo.Tickets AS ticket
                ON ticket.booking_seat_id = bookingSeat.booking_seat_id
            INNER JOIN dbo.TripSeats AS tripSeat
                ON tripSeat.trip_seat_id = bookingSeat.trip_seat_id
            INNER JOIN dbo.Trips AS trip ON trip.trip_id = booking.trip_id
            INNER JOIN dbo.Routes AS route ON route.route_id = trip.route_id
            INNER JOIN dbo.Buses AS bus ON bus.bus_id = trip.bus_id
            INNER JOIN dbo.BusLevels AS level ON level.bus_level_id = bus.bus_level_id
            WHERE booking.passenger_id = @passengerId
            ORDER BY trip.departure_time DESC, ticket.ticket_number;
            """;
        command.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            tickets.Add(new PassengerTicketSummary(
                reader.GetInt64(0),
                reader.GetInt64(1),
                reader.GetString(2),
                reader.GetGuid(3),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.GetString(7),
                DateTime.SpecifyKind(reader.GetDateTime(8), DateTimeKind.Utc),
                DateTime.SpecifyKind(reader.GetDateTime(9), DateTimeKind.Utc),
                reader.GetString(10),
                reader.GetString(11),
                reader.GetString(12),
                reader.GetString(13),
                reader.GetDecimal(14),
                reader.GetString(15)));
        }

        return tickets;
    }

    private static async Task EnsurePassengerAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        Guid passengerId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT 1
            FROM dbo.Users AS u
            INNER JOIN dbo.Roles AS r ON r.role_id = u.role_id
            WHERE u.user_id = @passengerId
              AND u.account_status = 'Active'
              AND r.role_name = 'Passenger';
            """;
        command.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;
        if (await command.ExecuteScalarAsync(cancellationToken) is null)
        {
            throw new PassengerAccountNotFoundException();
        }
    }

    private static async Task ExpireExpiredHoldsAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE bookingSeat
            SET booking_seat_status = 'Expired'
            FROM dbo.BookingSeats AS bookingSeat
            INNER JOIN dbo.TripSeats AS tripSeat
                ON tripSeat.trip_seat_id = bookingSeat.trip_seat_id
            WHERE bookingSeat.booking_seat_status = 'Reserved'
              AND tripSeat.seat_status = 'Held'
              AND tripSeat.hold_expires_at <= SYSUTCDATETIME();

            UPDATE booking
            SET booking_status = 'Expired', updated_at = SYSUTCDATETIME()
            FROM dbo.Bookings AS booking
            WHERE booking.booking_status = 'AwaitingPayment'
              AND NOT EXISTS (
                  SELECT 1 FROM dbo.BookingSeats AS bookingSeat
                  WHERE bookingSeat.booking_id = booking.booking_id
                    AND bookingSeat.booking_seat_status = 'Reserved'
              );

            UPDATE payment
            SET payment_status = 'Cancelled'
            FROM dbo.Payments AS payment
            INNER JOIN dbo.Bookings AS booking ON booking.booking_id = payment.booking_id
            WHERE booking.booking_status = 'Expired'
              AND payment.payment_status IN ('Initiated', 'Pending');

            UPDATE dbo.TripSeats
            SET seat_status = 'Available', hold_expires_at = NULL
            WHERE seat_status = 'Held'
              AND hold_expires_at <= SYSUTCDATETIME();
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static async Task PopulateTicketTripDetailsAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        long tripId,
        List<PassengerTicketSummary> tickets,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            SELECT route.route_name, route.origin, route.destination,
                   trip.departure_time, trip.expected_arrival,
                   COALESCE(bus.bus_name, bus.plate_number), bus.plate_number,
                   level.level_name
            FROM dbo.Trips AS trip
            INNER JOIN dbo.Routes AS route ON route.route_id = trip.route_id
            INNER JOIN dbo.Buses AS bus ON bus.bus_id = trip.bus_id
            INNER JOIN dbo.BusLevels AS level ON level.bus_level_id = bus.bus_level_id
            WHERE trip.trip_id = @tripId;
            """;
        command.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new PassengerTripUnavailableException();
        }

        var routeName = reader.GetString(0);
        var origin = reader.GetString(1);
        var destination = reader.GetString(2);
        var departureTime = DateTime.SpecifyKind(reader.GetDateTime(3), DateTimeKind.Utc);
        var expectedArrival = DateTime.SpecifyKind(reader.GetDateTime(4), DateTimeKind.Utc);
        var busName = reader.GetString(5);
        var busPlateNumber = reader.GetString(6);
        var busLevel = reader.GetString(7);
        for (var index = 0; index < tickets.Count; index++)
        {
            tickets[index] = tickets[index] with
            {
                RouteName = routeName,
                Origin = origin,
                Destination = destination,
                DepartureTime = departureTime,
                ExpectedArrival = expectedArrival,
                BusName = busName,
                BusPlateNumber = busPlateNumber,
                BusLevel = busLevel
            };
        }
    }

    private static void AddMoneyParameter(SqlCommand command, string name, decimal value)
    {
        var parameter = command.Parameters.Add(name, SqlDbType.Decimal);
        parameter.Precision = 10;
        parameter.Scale = 2;
        parameter.Value = value;
    }
}

public sealed class PassengerAccountNotFoundException : Exception { }
public sealed class PassengerTripUnavailableException : Exception { }
public sealed class InvalidSeatCountException : Exception { }
public sealed class PassengerSeatsUnavailableException : Exception { }
public sealed class PassengerExistingHoldException : Exception { }
public sealed class PassengerBookingNotFoundException : Exception { }
public sealed class PassengerHoldExpiredException : Exception { }
public sealed class PassengerBookingNotPayableException : Exception { }
