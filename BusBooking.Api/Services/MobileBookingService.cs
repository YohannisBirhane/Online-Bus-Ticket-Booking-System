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
        var lineup = await GetDriverLineupStatusAsync(connection, driverId, cancellationToken);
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

        return new DriverDashboardResponse(profile, assignment, trips, lineup);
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

        await using (var lineupCheckCmd = connection.CreateCommand())
        {
            lineupCheckCmd.CommandText = """
                SELECT TOP 1 dl.queue_position, dl.status, r.route_name
                FROM dbo.DriverLineups dl
                INNER JOIN dbo.Routes r ON r.route_id = dl.route_id
                WHERE dl.driver_id = @driverId AND dl.status IN ('Active', 'Waiting')
                ORDER BY dl.lineup_id DESC;
                """;
            lineupCheckCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            await using var reader = await lineupCheckCmd.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new BookingConflictException("You must check in with the Driver Lineup Manager at the bus station before you can add a trip.");
            }

            var queuePosition = reader.GetInt32(0);
            var lineupStatus = reader.GetString(1);
            var routeName = reader.GetString(2);
            if (!string.Equals(lineupStatus, "Active", StringComparison.OrdinalIgnoreCase) || queuePosition != 1)
            {
                var ahead = Math.Max(1, queuePosition - 1);
                throw new BookingConflictException($"You are #{queuePosition} in the lineup for {routeName} ({ahead} driver(s) ahead of you). Only the Active driver (#1) can add a trip.");
            }
        }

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

        await using (var routeTripCheck = connection.CreateCommand())
        {
            routeTripCheck.CommandText = """
                SELECT COUNT(*) FROM dbo.Trips
                WHERE route_id = @routeId AND trip_status = 'Scheduled';
                """;
            routeTripCheck.Parameters.Add("@routeId", SqlDbType.BigInt).Value = assignment.RouteId;
            if (Convert.ToInt32(await routeTripCheck.ExecuteScalarAsync(cancellationToken)) > 0)
            {
                throw new BookingConflictException("There is already an active trip on this route. Wait until it is sold out and deleted.");
            }
        }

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
                       (SELECT COUNT(*) FROM dbo.TripSeats ts WHERE ts.trip_id = t.trip_id AND ts.seat_status = 'Available') AS seats_available,
                       t.route_id
                FROM dbo.Trips t WITH (UPDLOCK)
                INNER JOIN dbo.Buses b ON b.bus_id = t.bus_id
                WHERE t.trip_id = @tripId AND t.driver_id = @driverId;
                """;
            command.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
            command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;

            string? status;
            int seatsAvailable;
            long tripRouteId;
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new BookingNotFoundException("That trip was not found for this driver.");
                }
                status = reader.GetString(0);
                seatsAvailable = reader.GetInt32(2);
                tripRouteId = reader.GetInt64(3);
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

            // Advance the route lineup: complete current active driver and shift everyone behind 1 step forward.
            long? activeLineupRouteId = null;
            await using (var findLineupCmd = connection.CreateCommand())
            {
                findLineupCmd.Transaction = transaction;
                findLineupCmd.CommandText = """
                    SELECT TOP 1 route_id
                    FROM dbo.DriverLineups WITH (UPDLOCK)
                    WHERE driver_id = @driverId AND status IN ('Active', 'Waiting');
                    """;
                findLineupCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
                var routeObj = await findLineupCmd.ExecuteScalarAsync(cancellationToken);
                if (routeObj is not null and not DBNull)
                {
                    activeLineupRouteId = Convert.ToInt64(routeObj);
                }
            }

            await using (var completeLineupCmd = connection.CreateCommand())
            {
                completeLineupCmd.Transaction = transaction;
                completeLineupCmd.CommandText = """
                    UPDATE dbo.DriverLineups
                    SET status = 'Completed', completed_at = SYSUTCDATETIME()
                    WHERE driver_id = @driverId AND status IN ('Active', 'Waiting');
                    """;
                completeLineupCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
                await completeLineupCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            var lineupRouteId = activeLineupRouteId ?? tripRouteId;
            await AdvanceRouteLineupAsync(connection, transaction, lineupRouteId, cancellationToken);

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
            var totalAmount = pricePerSeat * seatNumbers.Count;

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

            var reservations = seatNumbers.Select(s => new ReservationResponse(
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
                string? ticketNumber = null;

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
                    var seatTicketNumber = seatReader.IsDBNull(2) ? ticketNumber : seatReader.GetString(2);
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
                reader.GetString(8),
                reader.GetInt32(9),
                reader.GetDecimal(10),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(11), DateTimeKind.Utc)),
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(12), DateTimeKind.Utc)),
                reader.GetString(13)));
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
                SELECT bs.booking_seat_id, bs.booking_id
                FROM dbo.Tickets tk WITH (UPDLOCK)
                INNER JOIN dbo.BookingSeats bs ON bs.booking_seat_id = tk.booking_seat_id
                INNER JOIN dbo.Bookings bk ON bk.booking_id = bs.booking_id
                WHERE tk.ticket_id = @ticketId AND bk.passenger_id = @passengerId AND tk.ticket_status = 'Issued';
                """;
            select.Parameters.Add("@ticketId", SqlDbType.BigInt).Value = ticketId;
            select.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

            long bookingSeatId;
            long bookingId;
            await using (var reader = await select.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new BookingNotFoundException("That ticket was not found or is already cancelled.");
                }
                bookingSeatId = reader.GetInt64(0);
                bookingId = reader.GetInt64(1);
            }

            await using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE dbo.Tickets SET ticket_status = 'Cancelled' WHERE ticket_id = @ticketId;
                UPDATE dbo.BookingSeats SET booking_seat_status = 'Cancelled' WHERE booking_seat_id = @bookingSeatId;
                UPDATE ts SET ts.seat_status = 'Available', ts.hold_expires_at = NULL
                FROM dbo.TripSeats ts
                INNER JOIN dbo.BookingSeats bs ON bs.trip_seat_id = ts.trip_seat_id
                WHERE bs.booking_seat_id = @bookingSeatId;
                IF NOT EXISTS (
                    SELECT 1 FROM dbo.BookingSeats
                    WHERE booking_id = @bookingId AND booking_seat_status IN ('Reserved', 'Confirmed')
                )
                    UPDATE dbo.Bookings SET booking_status = 'Cancelled', updated_at = SYSUTCDATETIME() WHERE booking_id = @bookingId;
                """;
            update.Parameters.Add("@ticketId", SqlDbType.BigInt).Value = ticketId;
            update.Parameters.Add("@bookingSeatId", SqlDbType.BigInt).Value = bookingSeatId;
            update.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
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
            SELECT u.full_name, u.phone_number,
                   CAST(ts.seat_number AS varchar(10)) AS seat_numbers,
                   tk.ticket_number,
                   (
                       SELECT COUNT(*) FROM dbo.BookingSeats bs3
                       INNER JOIN dbo.Bookings b3 ON b3.booking_id = bs3.booking_id
                       INNER JOIN dbo.Tickets tk3 ON tk3.booking_seat_id = bs3.booking_seat_id
                       WHERE b3.trip_id = @tripId AND b3.passenger_id = u.user_id AND tk3.ticket_status = 'Issued'
                   ) AS total_seats
            FROM dbo.Tickets tk
            INNER JOIN dbo.BookingSeats bs ON bs.booking_seat_id = tk.booking_seat_id
            INNER JOIN dbo.TripSeats ts ON ts.trip_seat_id = bs.trip_seat_id
            INNER JOIN dbo.Bookings bk ON bk.booking_id = bs.booking_id
            INNER JOIN dbo.Users u ON u.user_id = bk.passenger_id
            WHERE bk.trip_id = @tripId AND tk.ticket_status = 'Issued'
            ORDER BY tk.issued_at;
            """;
        command.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            passengers.Add(new PassengerManifestEntry(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetString(2),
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

    public async Task<IReadOnlyList<RouteOptionResponse>> GetRoutesAsync(
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        return await LoadRouteOptionsAsync(connection, null, cancellationToken);
    }

    public async Task<LineupManagerDashboardResponse> GetLineupManagerDashboardAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        var profile = await GetProfileAsync(connection, userId, cancellationToken);
        var routes = await LoadRouteOptionsAsync(connection, null, cancellationToken);

        var drivers = new List<StationDriverOptionResponse>();
        await using (var driverCmd = connection.CreateCommand())
        {
            driverCmd.CommandText = """
                SELECT d.driver_id, u.user_id, u.full_name, u.phone_number,
                       COALESCE(b.bus_name, 'Bus ' + b.plate_number), b.plate_number,
                       r.route_id, r.route_name,
                       CASE WHEN EXISTS (
                           SELECT 1 FROM dbo.Trips t WHERE t.driver_id = d.driver_id AND t.trip_status = 'Scheduled'
                       ) THEN 1 ELSE 0 END AS has_active_trip,
                       dl.queue_position
                FROM dbo.Drivers d
                INNER JOIN dbo.Users u ON u.user_id = d.user_id
                INNER JOIN dbo.DriverAssignments da ON da.driver_id = d.driver_id
                INNER JOIN dbo.Buses b ON b.bus_id = da.bus_id
                INNER JOIN dbo.Routes r ON r.route_id = da.route_id
                LEFT JOIN dbo.DriverLineups dl ON dl.driver_id = d.driver_id AND dl.status IN ('Active', 'Waiting')
                WHERE u.account_status = 'Active'
                ORDER BY u.full_name;
                """;
            await using var reader = await driverCmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var pos = reader.IsDBNull(9) ? (int?)null : reader.GetInt32(9);
                drivers.Add(new StationDriverOptionResponse(
                    reader.GetGuid(0).ToString(),
                    reader.GetGuid(1).ToString(),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetString(5),
                    reader.GetInt64(6),
                    reader.GetString(7),
                    reader.GetInt32(8) == 1,
                    pos.HasValue,
                    pos));
            }
        }

        var allLineupEntries = await LoadAllActiveLineupEntriesAsync(connection, null, cancellationToken);

        // Also check active scheduled trips per route
        var activeTripByRoute = new Dictionary<long, string>();
        await using (var tripCmd = connection.CreateCommand())
        {
            tripCmd.CommandText = """
                SELECT t.route_id, u.full_name
                FROM dbo.Trips t
                INNER JOIN dbo.Drivers d ON d.driver_id = t.driver_id
                INNER JOIN dbo.Users u ON u.user_id = d.user_id
                WHERE t.trip_status = 'Scheduled';
                """;
            await using var reader = await tripCmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                activeTripByRoute[reader.GetInt64(0)] = reader.GetString(1);
            }
        }

        var routeLineups = routes.Select(route =>
        {
            var queue = allLineupEntries
                .Where(e => e.RouteId == route.RouteId)
                .OrderBy(e => e.QueuePosition)
                .ToList();
            var hasTrip = activeTripByRoute.TryGetValue(route.RouteId, out var tripOwnerName);
            var activeDriverName = tripOwnerName ?? queue.FirstOrDefault(e => e.Status == "Active")?.DriverName;
            return new RouteLineupGroupResponse(
                route.RouteId,
                route.RouteName,
                route.Origin,
                route.Destination,
                hasTrip,
                activeDriverName,
                queue);
        }).ToList();

        return new LineupManagerDashboardResponse(profile, routes, drivers, routeLineups);
    }

    public async Task<LineupManagerDashboardResponse> CheckInDriverToLineupAsync(
        Guid managerUserId,
        CheckInDriverRequest request,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(request.DriverId, out var driverId))
        {
            throw new ArgumentException("Select a valid driver.");
        }

        if (request.RouteId <= 0)
        {
            throw new ArgumentException("Select a valid route.");
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            // Verify route exists
            string routeName;
            await using (var routeCmd = connection.CreateCommand())
            {
                routeCmd.Transaction = transaction;
                routeCmd.CommandText = "SELECT route_name FROM dbo.Routes WHERE route_id = @routeId;";
                routeCmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = request.RouteId;
                var result = await routeCmd.ExecuteScalarAsync(cancellationToken);
                if (result is null or DBNull)
                {
                    throw new BookingNotFoundException("Selected route was not found.");
                }
                routeName = (string)result;
            }

            // Verify driver and user
            Guid driverUserId;
            string driverName;
            long currentRouteId;
            await using (var drvCmd = connection.CreateCommand())
            {
                drvCmd.Transaction = transaction;
                drvCmd.CommandText = """
                    SELECT d.user_id, u.full_name, da.route_id
                    FROM dbo.Drivers d WITH (UPDLOCK)
                    INNER JOIN dbo.Users u ON u.user_id = d.user_id
                    INNER JOIN dbo.DriverAssignments da ON da.driver_id = d.driver_id
                    WHERE d.driver_id = @driverId;
                    """;
                drvCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
                await using var reader = await drvCmd.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new BookingNotFoundException("Selected driver or bus assignment was not found.");
                }
                driverUserId = reader.GetGuid(0);
                driverName = reader.GetString(1);
                currentRouteId = reader.GetInt64(2);
            }

            // Check if driver already has an active trip
            await using (var tripCheck = connection.CreateCommand())
            {
                tripCheck.Transaction = transaction;
                tripCheck.CommandText = """
                    SELECT COUNT(*) FROM dbo.Trips
                    WHERE driver_id = @driverId AND trip_status = 'Scheduled';
                    """;
                tripCheck.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
                if (Convert.ToInt32(await tripCheck.ExecuteScalarAsync(cancellationToken)) > 0)
                {
                    throw new BookingConflictException($"{driverName} already has an active scheduled trip.");
                }
            }

            // Check if driver is already in a lineup
            await using (var lineupCheck = connection.CreateCommand())
            {
                lineupCheck.Transaction = transaction;
                lineupCheck.CommandText = """
                    SELECT TOP 1 r.route_name, dl.queue_position
                    FROM dbo.DriverLineups dl
                    INNER JOIN dbo.Routes r ON r.route_id = dl.route_id
                    WHERE dl.driver_id = @driverId AND dl.status IN ('Active', 'Waiting');
                    """;
                lineupCheck.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
                await using var reader = await lineupCheck.ExecuteReaderAsync(cancellationToken);
                if (await reader.ReadAsync(cancellationToken))
                {
                    throw new BookingConflictException(
                        $"{driverName} is already in the lineup for {reader.GetString(0)} at position #{reader.GetInt32(1)}.");
                }
            }

            // Update driver's assigned route if he entered the station for a different route
            if (currentRouteId != request.RouteId)
            {
                await using var updateAssignCmd = connection.CreateCommand();
                updateAssignCmd.Transaction = transaction;
                updateAssignCmd.CommandText = """
                    DECLARE @routePrice decimal(10,2) = (
                        SELECT TOP 1 price_per_seat FROM dbo.DriverAssignments WHERE route_id = @routeId
                    );
                    UPDATE dbo.DriverAssignments
                    SET route_id = @routeId,
                        price_per_seat = COALESCE(@routePrice, price_per_seat),
                        assigned_at = SYSUTCDATETIME()
                    WHERE driver_id = @driverId;
                    """;
                updateAssignCmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = request.RouteId;
                updateAssignCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
                await updateAssignCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            // If there is already an active scheduled trip on this route whose owner is not yet in DriverLineups, add him at #1 Active
            await using (var syncExistingCmd = connection.CreateCommand())
            {
                syncExistingCmd.Transaction = transaction;
                syncExistingCmd.CommandText = """
                    INSERT INTO dbo.DriverLineups (route_id, driver_id, queue_position, status, entered_at, promoted_at)
                    SELECT TOP 1 t.route_id, t.driver_id, 1, 'Active', t.created_at, t.created_at
                    FROM dbo.Trips t
                    WHERE t.route_id = @routeId
                      AND t.trip_status = 'Scheduled'
                      AND NOT EXISTS (
                          SELECT 1 FROM dbo.DriverLineups dl
                          WHERE dl.route_id = @routeId AND dl.status IN ('Active', 'Waiting')
                      );
                    """;
                syncExistingCmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = request.RouteId;
                await syncExistingCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            // Determine next queue position for this route
            int maxPosition;
            await using (var posCmd = connection.CreateCommand())
            {
                posCmd.Transaction = transaction;
                posCmd.CommandText = """
                    SELECT COALESCE(MAX(queue_position), 0)
                    FROM dbo.DriverLineups WITH (UPDLOCK)
                    WHERE route_id = @routeId AND status IN ('Active', 'Waiting');
                    """;
                posCmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = request.RouteId;
                maxPosition = Convert.ToInt32(await posCmd.ExecuteScalarAsync(cancellationToken));
            }

            var newPosition = maxPosition + 1;
            var newStatus = newPosition == 1 ? "Active" : "Waiting";

            await using (var insertCmd = connection.CreateCommand())
            {
                insertCmd.Transaction = transaction;
                insertCmd.CommandText = """
                    INSERT INTO dbo.DriverLineups
                        (route_id, driver_id, queue_position, status, entered_at, promoted_at)
                    VALUES
                        (@routeId, @driverId, @pos, @status, SYSUTCDATETIME(),
                         CASE WHEN @status = 'Active' THEN SYSUTCDATETIME() ELSE NULL END);
                    """;
                insertCmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = request.RouteId;
                insertCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
                insertCmd.Parameters.Add("@pos", SqlDbType.Int).Value = newPosition;
                insertCmd.Parameters.Add("@status", SqlDbType.VarChar, 20).Value = newStatus;
                await insertCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            if (newPosition == 1)
            {
                await InsertNotificationAsync(
                    connection,
                    transaction,
                    driverUserId,
                    "You Are the Active Driver (#1)",
                    $"You checked in for {routeName}. There is no active trip ahead of you, so you are #1 (Active Trip Owner) and can now add your trip.",
                    "LineupActive",
                    null,
                    cancellationToken);
            }
            else
            {
                var aheadCount = newPosition - 1;
                await InsertNotificationAsync(
                    connection,
                    transaction,
                    driverUserId,
                    $"Added to Station Lineup (#{newPosition})",
                    $"You checked in for {routeName}. There is already an active trip/driver ahead, so you are in the lineup at position #{newPosition} ({aheadCount} driver(s) in front of you).",
                    "LineupJoined",
                    null,
                    cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return await GetLineupManagerDashboardAsync(managerUserId, cancellationToken);
    }

    public async Task<LineupManagerDashboardResponse> RemoveDriverFromLineupAsync(
        Guid managerUserId,
        long lineupId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            long routeId;
            Guid driverId;
            string status;
            await using (var selectCmd = connection.CreateCommand())
            {
                selectCmd.Transaction = transaction;
                selectCmd.CommandText = """
                    SELECT route_id, driver_id, status
                    FROM dbo.DriverLineups WITH (UPDLOCK)
                    WHERE lineup_id = @lineupId AND status IN ('Active', 'Waiting');
                    """;
                selectCmd.Parameters.Add("@lineupId", SqlDbType.BigInt).Value = lineupId;
                await using var reader = await selectCmd.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new BookingNotFoundException("That lineup entry was not found or already completed.");
                }
                routeId = reader.GetInt64(0);
                driverId = reader.GetGuid(1);
                status = reader.GetString(2);
            }

            if (status == "Active")
            {
                await using var activeTripCmd = connection.CreateCommand();
                activeTripCmd.Transaction = transaction;
                activeTripCmd.CommandText = """
                    SELECT COUNT(*) FROM dbo.Trips
                    WHERE driver_id = @driverId AND trip_status = 'Scheduled';
                    """;
                activeTripCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
                if (Convert.ToInt32(await activeTripCmd.ExecuteScalarAsync(cancellationToken)) > 0)
                {
                    throw new BookingConflictException("Cannot remove the active driver while they have an active scheduled trip.");
                }
            }

            await using (var cancelCmd = connection.CreateCommand())
            {
                cancelCmd.Transaction = transaction;
                cancelCmd.CommandText = """
                    UPDATE dbo.DriverLineups
                    SET status = 'Cancelled', completed_at = SYSUTCDATETIME()
                    WHERE lineup_id = @lineupId;
                    """;
                cancelCmd.Parameters.Add("@lineupId", SqlDbType.BigInt).Value = lineupId;
                await cancelCmd.ExecuteNonQueryAsync(cancellationToken);
            }

            await AdvanceRouteLineupAsync(connection, transaction, routeId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }

        return await GetLineupManagerDashboardAsync(managerUserId, cancellationToken);
    }

    public async Task<NotificationBoardResponse> GetNotificationsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await GenerateUpcomingTripNotificationsAsync(cancellationToken);

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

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

        var unreadCount = items.Count(n => !n.IsRead);
        return new NotificationBoardResponse(unreadCount, items);
    }

    public async Task MarkNotificationReadAsync(
        Guid userId,
        long notificationId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            UPDATE dbo.Notifications
            SET is_read = 1
            WHERE notification_id = @notificationId AND user_id = @userId;
            """;
        cmd.Parameters.Add("@notificationId", SqlDbType.BigInt).Value = notificationId;
        cmd.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        if (await cmd.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new BookingNotFoundException("Notification not found.");
        }
    }

    public async Task MarkAllNotificationsReadAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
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
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM dbo.Notifications WHERE notification_id = @notificationId AND user_id = @userId;";
        cmd.Parameters.Add("@notificationId", SqlDbType.BigInt).Value = notificationId;
        cmd.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        if (await cmd.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            throw new BookingNotFoundException("Notification not found.");
        }
    }

    public async Task DeleteAllNotificationsAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "DELETE FROM dbo.Notifications WHERE user_id = @userId;";
        cmd.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
        await cmd.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task GenerateUpcomingTripNotificationsAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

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
            var localDeparture = TimeZoneInfo.ConvertTimeFromUtc(
                item.DepartureUtc,
                TimeZoneInfo.Local);
            var timingText = minutesRemaining == 0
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

    public async Task<FeedbackBoardResponse> GetFeedbackBoardAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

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
        var isDriverSender = string.Equals(senderRole, "Driver", StringComparison.OrdinalIgnoreCase);

        if (isDriverSender && !string.Equals(recipientType, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Drivers can only send feedback to the default system Admin.");
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        var senderProfile = await GetProfileAsync(connection, senderUserId, cancellationToken);

        Guid recipientUserId;
        string recipientName;
        string resolvedRecipientRole;

        if (string.Equals(recipientType, "Admin", StringComparison.OrdinalIgnoreCase))
        {
            // Always resolve the single Default Admin automatically; caller cannot choose admin name.
            await using var adminCmd = connection.CreateCommand();
            adminCmd.CommandText = """
                SELECT TOP 1 u.user_id, u.full_name
                FROM dbo.Users u
                INNER JOIN dbo.Roles r ON r.role_id = u.role_id
                WHERE r.role_name IN ('Admin', 'Administrator') AND u.account_status = 'Active'
                ORDER BY u.created_at ASC;
                """;
            await using var reader = await adminCmd.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new BookingNotFoundException("No default system Admin account was found.");
            }
            recipientUserId = reader.GetGuid(0);
            recipientName = "System Admin (Default)";
            resolvedRecipientRole = "Admin";
        }
        else if (string.Equals(recipientType, "Driver", StringComparison.OrdinalIgnoreCase))
        {
            if (!Guid.TryParse(request.RecipientUserId, out recipientUserId))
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
            recipientName = (string)nameObj;
            resolvedRecipientRole = "Driver";
        }
        else
        {
            throw new ArgumentException("Select a valid recipient type (Driver or Admin).");
        }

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

    private static async Task<DriverLineupStatusResponse> GetDriverLineupStatusAsync(
        SqlConnection connection,
        Guid driverId,
        CancellationToken cancellationToken)
    {
        long? routeId = null;
        string? routeName = null;
        int queuePosition = 0;
        string? status = null;

        await using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = """
                SELECT TOP 1 dl.route_id, r.route_name, dl.queue_position, dl.status
                FROM dbo.DriverLineups dl
                INNER JOIN dbo.Routes r ON r.route_id = dl.route_id
                WHERE dl.driver_id = @driverId AND dl.status IN ('Active', 'Waiting')
                ORDER BY dl.lineup_id DESC;
                """;
            cmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
            if (await reader.ReadAsync(cancellationToken))
            {
                routeId = reader.GetInt64(0);
                routeName = reader.GetString(1);
                queuePosition = reader.GetInt32(2);
                status = reader.GetString(3);
            }
        }

        if (routeId is null)
        {
            return new DriverLineupStatusResponse(
                false,
                false,
                0,
                0,
                null,
                null,
                Array.Empty<LineupEntryResponse>());
        }

        var allEntries = await LoadAllActiveLineupEntriesAsync(connection, routeId.Value, cancellationToken);
        var isActive = string.Equals(status, "Active", StringComparison.OrdinalIgnoreCase) && queuePosition == 1;
        return new DriverLineupStatusResponse(
            true,
            isActive,
            queuePosition,
            Math.Max(0, queuePosition - 1),
            routeId,
            routeName,
            allEntries);
    }

    private static async Task<IReadOnlyList<RouteOptionResponse>> LoadRouteOptionsAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        CancellationToken cancellationToken)
    {
        var routes = new List<RouteOptionResponse>();
        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            SELECT route_id, route_name, origin, destination
            FROM dbo.Routes
            ORDER BY route_id;
            """;
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            routes.Add(new RouteOptionResponse(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetString(3)));
        }
        return routes;
    }

    private static async Task<IReadOnlyList<LineupEntryResponse>> LoadAllActiveLineupEntriesAsync(
        SqlConnection connection,
        long? filterRouteId,
        CancellationToken cancellationToken)
    {
        var entries = new List<LineupEntryResponse>();
        await using var cmd = connection.CreateCommand();
        var whereClause = filterRouteId.HasValue
            ? "WHERE dl.status IN ('Active', 'Waiting') AND dl.route_id = @routeId"
            : "WHERE dl.status IN ('Active', 'Waiting')";
        cmd.CommandText = $"""
            SELECT dl.lineup_id, dl.route_id, r.route_name, dl.driver_id,
                   u.full_name, u.phone_number,
                   COALESCE(b.bus_name, 'Bus ' + b.plate_number), b.plate_number,
                   dl.queue_position, dl.status,
                   CASE WHEN EXISTS (
                       SELECT 1 FROM dbo.Trips t
                       WHERE t.driver_id = dl.driver_id AND t.trip_status = 'Scheduled'
                   ) THEN 1 ELSE 0 END AS has_active_trip,
                   dl.entered_at
            FROM dbo.DriverLineups dl
            INNER JOIN dbo.Routes r ON r.route_id = dl.route_id
            INNER JOIN dbo.Drivers d ON d.driver_id = dl.driver_id
            INNER JOIN dbo.Users u ON u.user_id = d.user_id
            INNER JOIN dbo.DriverAssignments da ON da.driver_id = d.driver_id
            INNER JOIN dbo.Buses b ON b.bus_id = da.bus_id
            {whereClause}
            ORDER BY dl.route_id, dl.queue_position ASC, dl.entered_at ASC;
            """;
        if (filterRouteId.HasValue)
        {
            cmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = filterRouteId.Value;
        }

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            entries.Add(new LineupEntryResponse(
                reader.GetInt64(0),
                reader.GetInt64(1),
                reader.GetString(2),
                reader.GetGuid(3).ToString(),
                reader.GetString(4),
                reader.GetString(5),
                reader.GetString(6),
                reader.GetString(7),
                reader.GetInt32(8),
                reader.GetString(9),
                reader.GetInt32(10) == 1,
                new DateTimeOffset(DateTime.SpecifyKind(reader.GetDateTime(11), DateTimeKind.Utc))));
        }

        return entries;
    }

    private static async Task AdvanceRouteLineupAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        long routeId,
        CancellationToken cancellationToken)
    {
        var remaining = new List<(long LineupId, Guid DriverUserId, int OldPos, string OldStatus, string RouteName)>();
        await using (var selectCmd = connection.CreateCommand())
        {
            selectCmd.Transaction = transaction;
            selectCmd.CommandText = """
                SELECT dl.lineup_id, d.user_id, dl.queue_position, dl.status, r.route_name
                FROM dbo.DriverLineups dl WITH (UPDLOCK)
                INNER JOIN dbo.Drivers d ON d.driver_id = dl.driver_id
                INNER JOIN dbo.Routes r ON r.route_id = dl.route_id
                WHERE dl.route_id = @routeId AND dl.status IN ('Active', 'Waiting')
                ORDER BY dl.queue_position ASC, dl.entered_at ASC;
                """;
            selectCmd.Parameters.Add("@routeId", SqlDbType.BigInt).Value = routeId;
            await using var reader = await selectCmd.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                remaining.Add((
                    reader.GetInt64(0),
                    reader.GetGuid(1),
                    reader.GetInt32(2),
                    reader.GetString(3),
                    reader.GetString(4)));
            }
        }

        for (var i = 0; i < remaining.Count; i++)
        {
            var entry = remaining[i];
            var newPos = i + 1;
            var newStatus = newPos == 1 ? "Active" : "Waiting";
            var becameActive = newPos == 1 && !string.Equals(entry.OldStatus, "Active", StringComparison.OrdinalIgnoreCase);
            var movedForward = newPos < entry.OldPos;

            await using var updateCmd = connection.CreateCommand();
            updateCmd.Transaction = transaction;
            updateCmd.CommandText = """
                UPDATE dbo.DriverLineups
                SET queue_position = @newPos,
                    status = @newStatus,
                    promoted_at = CASE WHEN @becameActive = 1 THEN SYSUTCDATETIME() ELSE promoted_at END
                WHERE lineup_id = @lineupId;
                """;
            updateCmd.Parameters.Add("@newPos", SqlDbType.Int).Value = newPos;
            updateCmd.Parameters.Add("@newStatus", SqlDbType.VarChar, 20).Value = newStatus;
            updateCmd.Parameters.Add("@becameActive", SqlDbType.Bit).Value = becameActive ? 1 : 0;
            updateCmd.Parameters.Add("@lineupId", SqlDbType.BigInt).Value = entry.LineupId;
            await updateCmd.ExecuteNonQueryAsync(cancellationToken);

            if (becameActive)
            {
                await InsertNotificationAsync(
                    connection,
                    transaction,
                    entry.DriverUserId,
                    "You Are Now the Active Driver!",
                    $"The previous active trip on {entry.RouteName} was closed. You are now #1 (Active Trip Owner) in the lineup! You can now add your trip.",
                    "LineupActive",
                    null,
                    cancellationToken);
            }
            else if (movedForward)
            {
                var ahead = newPos - 1;
                await InsertNotificationAsync(
                    connection,
                    transaction,
                    entry.DriverUserId,
                    $"Lineup Moved Forward (#{newPos})",
                    $"You moved one step forward in the {entry.RouteName} lineup! Your new position is #{newPos} ({ahead} driver(s) in front of you).",
                    "LineupMoved",
                    null,
                    cancellationToken);
            }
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
