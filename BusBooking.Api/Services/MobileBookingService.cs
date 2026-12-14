using System.Data;
using BusBooking.Api.Contracts;
using BusBooking.Api.Validation;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed record AuthenticatedUser(
    Guid UserId,
    string FullName,
    string Email,
    string PhoneNumber,
    string RoleName);

public sealed class BookingConflictException(string message) : Exception(message);

public sealed class BookingNotFoundException(string message) : Exception(message);

public sealed class MobileBookingService(
    string connectionString,
    ILogger<MobileBookingService> logger)
{
    private static readonly TimeSpan SeatHoldDuration = TimeSpan.FromMinutes(1);

    public async Task<AuthenticatedUser?> AuthenticateAsync(
        string? email,
        string? password,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            return null;
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.user_id, u.full_name, u.email, u.phone_number, u.password_hash,
                   r.role_name, u.account_status
            FROM dbo.Users u
            INNER JOIN dbo.Roles r ON r.role_id = u.role_id
            WHERE u.email = @email;
            """;
        command.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = email.Trim().ToLowerInvariant();

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken) ||
            !string.Equals(reader.GetString(6), "Active", StringComparison.OrdinalIgnoreCase) ||
            !PasswordHasher.Verify(password, reader.GetString(4)))
        {
            return null;
        }

        return new AuthenticatedUser(
            reader.GetGuid(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetString(5));
    }

    public async Task<DriverDashboardResponse> GetDriverDashboardAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await ExpirePendingReservationsAsync(connection, null, cancellationToken);

        var profile = await GetProfileAsync(connection, userId, cancellationToken);
        var driverId = await GetDriverIdAsync(connection, userId, cancellationToken);
        var assignment = await GetDriverAssignmentAsync(connection, driverId, cancellationToken);
        var trips = new List<DriverTripResponse>();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.trip_id, r.origin, r.destination, b.bus_name, bl.level_name,
                   b.seat_capacity, t.departure_time, t.expected_arrival, da.price_per_seat, t.trip_status,
                   (
                       SELECT COUNT(*) FROM dbo.TripSeats ts
                       WHERE ts.trip_id = t.trip_id AND ts.seat_status = 'Available'
                   ) AS seats_available
            FROM dbo.Trips t
            INNER JOIN dbo.Routes r ON r.route_id = t.route_id
            INNER JOIN dbo.Buses b ON b.bus_id = t.bus_id
            INNER JOIN dbo.BusLevels bl ON bl.bus_level_id = b.bus_level_id
            INNER JOIN dbo.DriverAssignments da ON da.driver_id = t.driver_id AND da.bus_id = t.bus_id AND da.route_id = t.route_id
            WHERE t.driver_id = @driverId AND t.trip_status <> 'Cancelled'
            ORDER BY t.departure_time;
            """;
        command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;

        var tripRows = new List<(
            long TripId,
            string Origin,
            string Destination,
            string BusName,
            string BusLevel,
            int Capacity,
            DateTime DepartureTime,
            DateTime ExpectedArrival,
            decimal Fare,
            string Status,
            int SeatsAvailable)>();
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                tripRows.Add((
                    reader.GetInt64(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetInt32(5),
                    reader.GetDateTime(6),
                    reader.GetDateTime(7),
                    reader.GetDecimal(8),
                    reader.GetString(9),
                    reader.GetInt32(10)));
            }
        }

        foreach (var trip in tripRows)
        {
            trips.Add(new DriverTripResponse(
                trip.TripId.ToString(),
                trip.Origin,
                trip.Destination,
                trip.BusName,
                trip.BusLevel,
                trip.Capacity,
                new DateTimeOffset(DateTime.SpecifyKind(trip.DepartureTime, DateTimeKind.Utc)),
                new DateTimeOffset(DateTime.SpecifyKind(trip.ExpectedArrival, DateTimeKind.Utc)),
                trip.Fare,
                trip.Status,
                trip.SeatsAvailable,
                await GetPassengerManifestAsync(connection, trip.TripId, cancellationToken)));
        }

        return new DriverDashboardResponse(profile, assignment, trips);
    }

    public async Task<DriverTripResponse> CreateTripAsync(
        Guid userId,
        CreateTripRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ExpectedArrival <= request.DepartureTime)
        {
            throw new ArgumentException("Expected arrival time must be after departure time.");
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        var driverId = await GetDriverIdAsync(connection, userId, cancellationToken);

        await using (var checkCmd = connection.CreateCommand())
        {
            checkCmd.CommandText = """
                SELECT COUNT(*) FROM dbo.Trips
                WHERE driver_id = @driverId AND trip_status = 'Scheduled';
                """;
            checkCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            var activeTripCount = Convert.ToInt32(await checkCmd.ExecuteScalarAsync(cancellationToken));
            if (activeTripCount > 0)
            {
                throw new BookingConflictException("You already have an active scheduled trip. One driver can only have 1 active trip at a time. Delete or complete your current trip to add another.");
            }
        }

        var assignment = await GetDriverAssignmentAsync(connection, driverId, cancellationToken);

        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        long tripId;
        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                INSERT INTO dbo.Trips
                    (route_id, bus_id, driver_id, created_by, departure_time, expected_arrival, trip_status, created_at)
                VALUES
                    (@routeId, @busId, @driverId, @createdBy, @departureTime, @expectedArrival, 'Scheduled', SYSUTCDATETIME());
                SELECT SCOPE_IDENTITY();
                """;
            command.Parameters.Add("@routeId", SqlDbType.BigInt).Value = assignment.RouteId;
            command.Parameters.Add("@busId", SqlDbType.BigInt).Value = assignment.BusId;
            command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            command.Parameters.Add("@createdBy", SqlDbType.UniqueIdentifier).Value = userId;
            command.Parameters.Add("@departureTime", SqlDbType.DateTime2).Value = request.DepartureTime.UtcDateTime;
            command.Parameters.Add("@expectedArrival", SqlDbType.DateTime2).Value = request.ExpectedArrival.UtcDateTime;

            tripId = Convert.ToInt64(await command.ExecuteScalarAsync(cancellationToken));

            for (var seat = 1; seat <= assignment.SeatCapacity; seat++)
            {
                await using var seatCommand = connection.CreateCommand();
                seatCommand.Transaction = transaction;
                seatCommand.CommandText = """
                    INSERT INTO dbo.TripSeats (trip_id, seat_number, seat_status)
                    VALUES (@tripId, @seatNumber, 'Available');
                    """;
                seatCommand.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                seatCommand.Parameters.Add("@seatNumber", SqlDbType.VarChar, 10).Value = seat.ToString();
                await seatCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        logger.LogInformation("Driver {DriverId} created trip {TripId}.", driverId, tripId);
        var dashboard = await GetDriverDashboardAsync(userId, cancellationToken);
        return dashboard.Trips.Single(trip => trip.TripId == tripId.ToString());
    }

    public async Task DeleteTripAsync(
        Guid userId,
        long tripId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        var driverId = await GetDriverIdAsync(connection, userId, cancellationToken);

        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                SELECT t.trip_status, b.seat_capacity,
                       (SELECT COUNT(*) FROM dbo.TripSeats ts WHERE ts.trip_id = t.trip_id AND ts.seat_status = 'Available') AS seats_available
                FROM dbo.Trips t WITH (UPDLOCK)
                INNER JOIN dbo.Buses b ON b.bus_id = t.bus_id
                WHERE t.trip_id = @tripId AND t.driver_id = @driverId;
                """;
            command.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
            command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;

            string? status;
            int seatsAvailable;
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new BookingNotFoundException("That trip was not found for this driver.");
                }
                status = reader.GetString(0);
                seatsAvailable = reader.GetInt32(2);
            }

            if (status == "Cancelled")
            {
                throw new BookingConflictException("This trip is already cancelled.");
            }

            if (seatsAvailable > 0)
            {
                throw new BookingConflictException($"You can only delete this trip after ALL seats are sold. Currently, {seatsAvailable} seats are still available.");
            }

            await using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE dbo.TripSeats
                SET seat_status = 'Blocked', hold_expires_at = NULL
                WHERE trip_id = @tripId;

                UPDATE dbo.Bookings
                SET booking_status = 'Cancelled', updated_at = SYSUTCDATETIME()
                WHERE trip_id = @tripId AND booking_status IN ('Pending', 'AwaitingPayment');

                UPDATE dbo.Trips SET trip_status = 'Cancelled', updated_at = SYSUTCDATETIME()
                WHERE trip_id = @tripId;
                """;
            update.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
            await update.ExecuteNonQueryAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<IReadOnlyList<PassengerTripResponse>> GetPassengerTripsAsync(
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await ExpirePendingReservationsAsync(connection, null, cancellationToken);

        var trips = new List<PassengerTripResponse>();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.trip_id, r.origin, r.destination, b.bus_name, bl.level_name,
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
            var occupiedStr = reader.GetString(10);
            trips.Add(new PassengerTripResponse(
                reader.GetInt64(0).ToString(),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3),
                reader.GetString(4),
                reader.GetInt32(5),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(6), DateTimeKind.Utc)),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(7), DateTimeKind.Utc)),
                reader.GetDecimal(8),
                reader.GetInt32(9),
                string.IsNullOrEmpty(occupiedStr)
                    ? Array.Empty<int>()
                    : occupiedStr.Split(',').Select(int.Parse).ToArray(),
                reader.GetString(11),
                reader.GetString(12)));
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
        if (seatNumbers == null || seatNumbers.Count == 0)
        {
            throw new ArgumentException("Select at least one seat.");
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        var reservedUntil = DateTime.UtcNow.Add(SeatHoldDuration);
        var reservations = new List<ReservationResponse>();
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

            foreach (var seatNumber in seatNumbers)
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

                var bookingRef = $"BK-{Guid.NewGuid():N}".Substring(0, 12).ToUpperInvariant();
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
                insertBooking.Parameters.Add("@amount", SqlDbType.Decimal).Value = pricePerSeat;
                var bookingId = Convert.ToInt64(await insertBooking.ExecuteScalarAsync(cancellationToken));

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

                reservations.Add(new ReservationResponse(
                    bookingId.ToString(),
                    tripId.ToString(),
                    seatNumber,
                    pricePerSeat,
                    "PendingPayment",
                    new DateTimeOffset(DateTime.SpecifyKind(reservedUntil, DateTimeKind.Utc)),
                    null,
                    plateNumber));
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        var totalAmount = reservations.Sum(r => r.TotalAmount);
        return new BatchReservationResponse(
            tripId.ToString(),
            reservations,
            totalAmount,
            "PendingPayment",
            new DateTimeOffset(DateTime.SpecifyKind(reservedUntil, DateTimeKind.Utc)),
            plateNumber);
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

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        var updatedReservations = new List<ReservationResponse>();
        string? plateNumber = null;
        string tripIdStr = "";

        try
        {
            foreach (var resIdStr in reservationIds)
            {
                if (!long.TryParse(resIdStr, out var bookingId))
                {
                    continue;
                }

                await using var select = connection.CreateCommand();
                select.Transaction = transaction;
                select.CommandText = """
                    SELECT b.trip_id, bs.booking_seat_id, bs.trip_seat_id, bs.seat_price, b.booking_status, ts.hold_expires_at, ts.seat_number, bus.plate_number
                    FROM dbo.Bookings b WITH (UPDLOCK)
                    INNER JOIN dbo.BookingSeats bs ON bs.booking_id = b.booking_id
                    INNER JOIN dbo.TripSeats ts ON ts.trip_seat_id = bs.trip_seat_id
                    INNER JOIN dbo.Trips tr ON tr.trip_id = b.trip_id
                    INNER JOIN dbo.Buses bus ON bus.bus_id = tr.bus_id
                    WHERE b.booking_id = @bookingId AND b.passenger_id = @passengerId;
                    """;
                select.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                select.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

                long tripId, bookingSeatId, tripSeatId;
                decimal seatPrice;
                string bookingStatus, seatNumberStr;
                DateTime? holdExpiresAt;
                await using (var reader = await select.ExecuteReaderAsync(cancellationToken))
                {
                    if (!await reader.ReadAsync(cancellationToken))
                    {
                        throw new BookingNotFoundException($"Reservation {bookingId} not found.");
                    }

                    tripId = reader.GetInt64(0);
                    tripIdStr = tripId.ToString();
                    bookingSeatId = reader.GetInt64(1);
                    tripSeatId = reader.GetInt64(2);
                    seatPrice = reader.GetDecimal(3);
                    bookingStatus = reader.GetString(4);
                    holdExpiresAt = reader.IsDBNull(5) ? null : reader.GetDateTime(5);
                    seatNumberStr = reader.GetString(6);
                    plateNumber = reader.GetString(7);
                }

                if (bookingStatus != "Pending" && bookingStatus != "AwaitingPayment")
                {
                    throw new BookingConflictException("This reservation is no longer awaiting payment.");
                }

                var expired = holdExpiresAt is null || holdExpiresAt <= DateTime.UtcNow;
                var finalStatus = expired ? "Expired" : succeeded ? "Paid" : "Cancelled";
                string? ticketNumber = null;

                if (expired)
                {
                    await using var updateExp = connection.CreateCommand();
                    updateExp.Transaction = transaction;
                    updateExp.CommandText = """
                        UPDATE dbo.Bookings SET booking_status = 'Expired', updated_at = SYSUTCDATETIME() WHERE booking_id = @bookingId;
                        UPDATE dbo.BookingSeats SET booking_seat_status = 'Expired' WHERE booking_seat_id = @bookingSeatId;
                        UPDATE dbo.TripSeats SET seat_status = 'Available', hold_expires_at = NULL WHERE trip_seat_id = @tripSeatId;
                        """;
                    updateExp.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                    updateExp.Parameters.Add("@bookingSeatId", SqlDbType.BigInt).Value = bookingSeatId;
                    updateExp.Parameters.Add("@tripSeatId", SqlDbType.BigInt).Value = tripSeatId;
                    await updateExp.ExecuteNonQueryAsync(cancellationToken);
                }
                else if (succeeded)
                {
                    ticketNumber = $"TKT-DB-{Guid.NewGuid():N}".Substring(0, 15).ToUpperInvariant();

                    await using var updatePaid = connection.CreateCommand();
                    updatePaid.Transaction = transaction;
                    updatePaid.CommandText = """
                        UPDATE dbo.Bookings SET booking_status = 'Confirmed', updated_at = SYSUTCDATETIME() WHERE booking_id = @bookingId;
                        UPDATE dbo.BookingSeats SET booking_seat_status = 'Confirmed' WHERE booking_seat_id = @bookingSeatId;
                        UPDATE dbo.TripSeats SET seat_status = 'Booked', hold_expires_at = NULL WHERE trip_seat_id = @tripSeatId;

                        INSERT INTO dbo.Payments (booking_id, payment_provider, transaction_reference, amount, currency, payment_status, paid_at, created_at)
                        VALUES (@bookingId, 'CBE_Birr', @txRef, @amount, 'ETB', 'Successful', SYSUTCDATETIME(), SYSUTCDATETIME());

                        INSERT INTO dbo.Tickets (booking_seat_id, ticket_number, qr_code_token, ticket_status, issued_at)
                        VALUES (@bookingSeatId, @ticketNumber, NEWID(), 'Issued', SYSUTCDATETIME());
                        """;
                    updatePaid.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                    updatePaid.Parameters.Add("@bookingSeatId", SqlDbType.BigInt).Value = bookingSeatId;
                    updatePaid.Parameters.Add("@tripSeatId", SqlDbType.BigInt).Value = tripSeatId;
                    updatePaid.Parameters.Add("@txRef", SqlDbType.VarChar, 100).Value = $"TXN-{Guid.NewGuid():N}".Substring(0, 16);
                    updatePaid.Parameters.Add("@amount", SqlDbType.Decimal).Value = seatPrice;
                    updatePaid.Parameters.Add("@ticketNumber", SqlDbType.VarChar, 30).Value = ticketNumber;
                    await updatePaid.ExecuteNonQueryAsync(cancellationToken);
                }
                else
                {
                    await using var updateFail = connection.CreateCommand();
                    updateFail.Transaction = transaction;
                    updateFail.CommandText = """
                        UPDATE dbo.Bookings SET booking_status = 'Cancelled', updated_at = SYSUTCDATETIME() WHERE booking_id = @bookingId;
                        UPDATE dbo.BookingSeats SET booking_seat_status = 'Cancelled' WHERE booking_seat_id = @bookingSeatId;
                        UPDATE dbo.TripSeats SET seat_status = 'Available', hold_expires_at = NULL WHERE trip_seat_id = @tripSeatId;
                        """;
                    updateFail.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                    updateFail.Parameters.Add("@bookingSeatId", SqlDbType.BigInt).Value = bookingSeatId;
                    updateFail.Parameters.Add("@tripSeatId", SqlDbType.BigInt).Value = tripSeatId;
                    await updateFail.ExecuteNonQueryAsync(cancellationToken);
                }

                updatedReservations.Add(new ReservationResponse(
                    bookingId.ToString(),
                    tripIdStr,
                    int.Parse(seatNumberStr),
                    seatPrice,
                    finalStatus,
                    null,
                    ticketNumber,
                    plateNumber));
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        var totalAmount = updatedReservations.Sum(r => r.TotalAmount);
        var firstStatus = updatedReservations.FirstOrDefault()?.Status ?? "Processed";
        return new BatchReservationResponse(
            tripIdStr,
            updatedReservations,
            totalAmount,
            firstStatus,
            null,
            plateNumber);
    }

    public async Task<IReadOnlyList<PassengerTicketResponse>> GetPassengerTicketsAsync(
        Guid passengerId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        var tickets = new List<PassengerTicketResponse>();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT tk.ticket_id, tk.ticket_number, t.trip_id, r.origin, r.destination, b.bus_name, bl.level_name, b.plate_number, CAST(ts.seat_number AS int), bk.total_amount, tk.issued_at, t.departure_time, tk.ticket_status
            FROM dbo.Tickets tk
            INNER JOIN dbo.BookingSeats bs ON bs.booking_seat_id = tk.booking_seat_id
            INNER JOIN dbo.Bookings bk ON bk.booking_id = bs.booking_id
            INNER JOIN dbo.Trips t ON t.trip_id = bk.trip_id
            INNER JOIN dbo.Routes r ON r.route_id = t.route_id
            INNER JOIN dbo.Buses b ON b.bus_id = t.bus_id
            INNER JOIN dbo.BusLevels bl ON bl.bus_level_id = b.bus_level_id
            INNER JOIN dbo.TripSeats ts ON ts.trip_seat_id = bs.trip_seat_id
            WHERE bk.passenger_id = @passengerId AND tk.ticket_status = 'Issued'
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
                reader.GetInt32(8),
                1,
                reader.GetDecimal(9),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(10), DateTimeKind.Utc)),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(11), DateTimeKind.Utc)),
                reader.GetString(12)));
        }

        return tickets;
    }

    public async Task DeletePassengerTicketAsync(
        Guid passengerId,
        long ticketId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken);

        try
        {
            await using var select = connection.CreateCommand();
            select.Transaction = transaction;
            select.CommandText = """
                SELECT tk.booking_seat_id, bs.booking_id, bs.trip_seat_id
                FROM dbo.Tickets tk WITH (UPDLOCK)
                INNER JOIN dbo.BookingSeats bs ON bs.booking_seat_id = tk.booking_seat_id
                INNER JOIN dbo.Bookings bk ON bk.booking_id = bs.booking_id
                WHERE tk.ticket_id = @ticketId AND bk.passenger_id = @passengerId AND tk.ticket_status = 'Issued';
                """;
            select.Parameters.Add("@ticketId", SqlDbType.BigInt).Value = ticketId;
            select.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

            long bookingSeatId, bookingId, tripSeatId;
            await using (var reader = await select.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new BookingNotFoundException("That ticket was not found or is already cancelled.");
                }
                bookingSeatId = reader.GetInt64(0);
                bookingId = reader.GetInt64(1);
                tripSeatId = reader.GetInt64(2);
            }

            await using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE dbo.Tickets SET ticket_status = 'Cancelled' WHERE ticket_id = @ticketId;
                UPDATE dbo.BookingSeats SET booking_seat_status = 'Cancelled' WHERE booking_seat_id = @bookingSeatId;
                UPDATE dbo.Bookings SET booking_status = 'Cancelled', updated_at = SYSUTCDATETIME() WHERE booking_id = @bookingId;
                UPDATE dbo.TripSeats SET seat_status = 'Available', hold_expires_at = NULL WHERE trip_seat_id = @tripSeatId;
                """;
            update.Parameters.Add("@ticketId", SqlDbType.BigInt).Value = ticketId;
            update.Parameters.Add("@bookingSeatId", SqlDbType.BigInt).Value = bookingSeatId;
            update.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
            update.Parameters.Add("@tripSeatId", SqlDbType.BigInt).Value = tripSeatId;
            await update.ExecuteNonQueryAsync(cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task ChangePasswordAsync(
        Guid userId,
        ChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.OldPassword) || string.IsNullOrWhiteSpace(request.NewPassword))
        {
            throw new ArgumentException("Enter your current password and your new password.");
        }

        if (request.NewPassword.Length < 8)
        {
            throw new ArgumentException("New password must be at least 8 characters long.");
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        string currentHash;
        await using (var select = connection.CreateCommand())
        {
            select.CommandText = "SELECT password_hash FROM dbo.Users WHERE user_id = @userId;";
            select.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
            var result = await select.ExecuteScalarAsync(cancellationToken);
            if (result is null or DBNull)
            {
                throw new BookingNotFoundException("User account not found.");
            }
            currentHash = (string)result;
        }

        if (!PasswordHasher.Verify(request.OldPassword, currentHash))
        {
            throw new ArgumentException("Your current password is incorrect.");
        }

        var newHash = PasswordHasher.Hash(request.NewPassword);
        await using var update = connection.CreateCommand();
        update.CommandText = "UPDATE dbo.Users SET password_hash = @newHash, updated_at = SYSUTCDATETIME() WHERE user_id = @userId;";
        update.Parameters.Add("@newHash", SqlDbType.NVarChar, 255).Value = newHash;
        update.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        await update.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<ProfileResponse> UpdateProfileAsync(
        Guid userId,
        ProfileUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var fullName = request.FullName?.Trim();
        var phone = PassengerSignUpValidation.NormalizePhone(request.PhoneNumber);
        var email = request.Email?.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(fullName) ||
            fullName.Length is < 2 or > 100 ||
            phone.Length is < 7 or > 20 ||
            string.IsNullOrWhiteSpace(email))
        {
            throw new ArgumentException("Enter a valid name, email address, and phone number.");
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var checkEmail = connection.CreateCommand())
        {
            checkEmail.CommandText = "SELECT COUNT(*) FROM dbo.Users WHERE email = @email AND user_id <> @userId;";
            checkEmail.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = email;
            checkEmail.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
            if (Convert.ToInt32(await checkEmail.ExecuteScalarAsync(cancellationToken)) > 0)
            {
                throw new ArgumentException("An account with that email address already exists.");
            }
        }

        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.Users
            SET full_name = @fullName, phone_number = @phone, email = @email, updated_at = SYSUTCDATETIME()
            WHERE user_id = @userId;
            """;
        command.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = fullName;
        command.Parameters.Add("@phone", SqlDbType.VarChar, 20).Value = phone;
        command.Parameters.Add("@email", SqlDbType.VarChar, 254).Value = email;
        command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        var rows = await command.ExecuteNonQueryAsync(cancellationToken);
        if (rows == 0)
        {
            throw new BookingNotFoundException("That user account no longer exists.");
        }

        return await GetProfileAsync(connection, userId, cancellationToken);
    }

    public async Task<ProfileResponse> GetUserProfileAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return await GetProfileAsync(connection, userId, cancellationToken);
    }

    private static async Task<ProfileResponse> GetProfileAsync(
        SqlConnection connection,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.full_name, u.email, u.phone_number, r.role_name
            FROM dbo.Users u
            INNER JOIN dbo.Roles r ON r.role_id = u.role_id
            WHERE u.user_id = @userId;
            """;
        command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new BookingNotFoundException("That user account no longer exists.");
        }

        return new ProfileResponse(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3));
    }

    private static async Task<Guid> GetDriverIdAsync(
        SqlConnection connection,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT driver_id FROM dbo.Drivers WHERE user_id = @userId;";
        command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        var result = await command.ExecuteScalarAsync(cancellationToken);
        if (result is null or DBNull)
        {
            throw new BookingNotFoundException("This user is not registered as a driver.");
        }
        return (Guid)result;
    }

    private static async Task<DriverAssignmentResponse> GetDriverAssignmentAsync(
        SqlConnection connection,
        Guid driverId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT b.bus_id, COALESCE(b.bus_name, 'Bus ' + b.plate_number), COALESCE(b.bus_model, 'Standard Model'),
                   bl.level_name, b.seat_capacity, b.plate_number,
                   r.route_id, r.origin, r.destination, da.price_per_seat,
                   u.full_name, u.phone_number
            FROM dbo.DriverAssignments da
            INNER JOIN dbo.Buses b ON b.bus_id = da.bus_id
            INNER JOIN dbo.BusLevels bl ON bl.bus_level_id = b.bus_level_id
            INNER JOIN dbo.Routes r ON r.route_id = da.route_id
            INNER JOIN dbo.Drivers d ON d.driver_id = da.driver_id
            INNER JOIN dbo.Users u ON u.user_id = d.user_id
            WHERE da.driver_id = @driverId;
            """;
        command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new BookingNotFoundException("No bus and route are assigned to this driver.");
        }

        return new DriverAssignmentResponse(
            reader.GetInt64(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetInt32(4),
            reader.GetString(5),
            reader.GetInt64(6),
            reader.GetString(7),
            reader.GetString(8),
            reader.GetDecimal(9),
            reader.GetString(10),
            reader.GetString(11));
    }

    private static async Task<IReadOnlyList<PassengerManifestEntry>> GetPassengerManifestAsync(
        SqlConnection connection,
        long tripId,
        CancellationToken cancellationToken)
    {
        var passengers = new List<PassengerManifestEntry>();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.full_name, u.phone_number, CAST(ts.seat_number AS int), tk.ticket_number,
                   (
                       SELECT COUNT(*) FROM dbo.Tickets tk2
                       INNER JOIN dbo.BookingSeats bs2 ON bs2.booking_seat_id = tk2.booking_seat_id
                       INNER JOIN dbo.Bookings b2 ON b2.booking_id = bs2.booking_id
                       WHERE b2.trip_id = @tripId AND b2.passenger_id = u.user_id AND tk2.ticket_status = 'Issued'
                   ) AS total_tickets
            FROM dbo.Tickets tk
            INNER JOIN dbo.BookingSeats bs ON bs.booking_seat_id = tk.booking_seat_id
            INNER JOIN dbo.Bookings b ON b.booking_id = bs.booking_id
            INNER JOIN dbo.Users u ON u.user_id = b.passenger_id
            INNER JOIN dbo.TripSeats ts ON ts.trip_seat_id = bs.trip_seat_id
            WHERE ts.trip_id = @tripId AND tk.ticket_status = 'Issued'
            ORDER BY CAST(ts.seat_number AS int);
            """;
        command.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            passengers.Add(new PassengerManifestEntry(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetString(3),
                reader.GetInt32(4)));
        }

        return passengers;
    }

    private static async Task ExpirePendingReservationsAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE dbo.TripSeats
            SET seat_status = 'Available', hold_expires_at = NULL
            WHERE seat_status = 'Held' AND hold_expires_at <= SYSUTCDATETIME();

            UPDATE dbo.BookingSeats
            SET booking_seat_status = 'Expired'
            WHERE booking_seat_status = 'Reserved' AND trip_seat_id IN (
                SELECT trip_seat_id FROM dbo.TripSeats WHERE seat_status = 'Available'
            );

            UPDATE dbo.Bookings
            SET booking_status = 'Expired', updated_at = SYSUTCDATETIME()
            WHERE booking_status IN ('Pending', 'AwaitingPayment') AND booking_id IN (
                SELECT booking_id FROM dbo.BookingSeats WHERE booking_seat_status = 'Expired'
            );
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
