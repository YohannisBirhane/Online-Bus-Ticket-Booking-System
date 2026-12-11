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
    private static readonly TimeSpan SeatHoldDuration = TimeSpan.FromMinutes(5);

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
        Guid driverId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await ExpirePendingReservationsAsync(connection, null, cancellationToken);

        var profile = await GetProfileAsync(connection, driverId, cancellationToken);
        var assignment = await GetDriverAssignmentAsync(connection, driverId, cancellationToken);
        var trips = new List<DriverTripResponse>();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.trip_id, r.origin, r.destination, b.bus_name, b.bus_level,
                   b.seat_capacity, t.departure_time, t.fare, t.status,
                   b.seat_capacity - (
                       SELECT COUNT(*) FROM dbo.SeatOccupancies o WHERE o.trip_id = t.trip_id
                   ) AS seats_available
            FROM dbo.Trips t
            INNER JOIN dbo.Routes r ON r.route_id = t.route_id
            INNER JOIN dbo.Buses b ON b.bus_id = t.bus_id
            WHERE t.driver_id = @driverId
            ORDER BY t.departure_time;
            """;
        command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;

        var tripRows = new List<(
            Guid TripId,
            string Origin,
            string Destination,
            string BusName,
            string BusLevel,
            int Capacity,
            DateTime DepartureTime,
            decimal Fare,
            string Status,
            int SeatsAvailable)>();
        await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
        {
            while (await reader.ReadAsync(cancellationToken))
            {
                tripRows.Add((
                    reader.GetGuid(0),
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetInt32(5),
                    reader.GetDateTime(6),
                    reader.GetDecimal(7),
                    reader.GetString(8),
                    reader.GetInt32(9)));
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
                trip.Fare,
                trip.Status,
                trip.SeatsAvailable,
                await GetPassengerManifestAsync(connection, trip.TripId, cancellationToken)));
        }

        return new DriverDashboardResponse(profile, assignment, trips);
    }

    public async Task<DriverTripResponse> CreateTripAsync(
        Guid driverId,
        CreateTripRequest request,
        CancellationToken cancellationToken)
    {
        if (request.DepartureTime <= DateTimeOffset.UtcNow)
        {
            throw new ArgumentException("Choose a departure time in the future.");
        }

        if (request.Fare is < 0 or > 1_000_000)
        {
            throw new ArgumentException("Enter a valid trip fare.");
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        var assignment = await GetDriverAssignmentAsync(connection, driverId, cancellationToken);
        var tripId = Guid.NewGuid();

        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                INSERT INTO dbo.Trips
                    (trip_id, driver_id, bus_id, route_id, departure_time, fare)
                VALUES
                    (@tripId, @driverId, @busId, @routeId, @departureTime, @fare);
                """;
            command.Parameters.Add("@tripId", SqlDbType.UniqueIdentifier).Value = tripId;
            command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            command.Parameters.Add("@busId", SqlDbType.Int).Value = assignment.BusId;
            command.Parameters.Add("@routeId", SqlDbType.Int).Value = assignment.RouteId;
            command.Parameters.Add("@departureTime", SqlDbType.DateTime2)
                .Value = request.DepartureTime.UtcDateTime;
            AddFareParameter(command, request.Fare);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        logger.LogInformation("Driver {DriverId} created trip {TripId}.", driverId, tripId);
        var dashboard = await GetDriverDashboardAsync(driverId, cancellationToken);
        return dashboard.Trips.Single(trip => trip.TripId == tripId.ToString());
    }

    public async Task DeleteTripAsync(
        Guid driverId,
        Guid tripId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            await using var command = connection.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = """
                SELECT status,
                    CASE WHEN EXISTS (
                        SELECT 1 FROM dbo.SeatReservations r
                        WHERE r.trip_id = t.trip_id AND r.status = 'Paid'
                    ) THEN 1 ELSE 0 END
                FROM dbo.Trips t WITH (UPDLOCK, HOLDLOCK)
                WHERE t.trip_id = @tripId AND t.driver_id = @driverId;
                """;
            command.Parameters.Add("@tripId", SqlDbType.UniqueIdentifier).Value = tripId;
            command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;

            string? status;
            bool hasPaidReservations;
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new BookingNotFoundException("That trip was not found for this driver.");
                }

                status = reader.GetString(0);
                hasPaidReservations = reader.GetInt32(1) == 1;
            }

            if (hasPaidReservations)
            {
                throw new BookingConflictException(
                    "This trip has paid passengers and cannot be deleted.");
            }

            if (status == "Cancelled")
            {
                throw new BookingConflictException("This trip is already cancelled.");
            }

            await using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText = """
                UPDATE dbo.SeatReservations
                SET status = 'Cancelled', reserved_until = NULL, updated_at = SYSUTCDATETIME()
                WHERE trip_id = @tripId AND status = 'PendingPayment';
                DELETE FROM dbo.SeatOccupancies
                WHERE trip_id = @tripId AND occupancy_status = 'Held';
                UPDATE dbo.Trips SET status = 'Cancelled' WHERE trip_id = @tripId;
                """;
            update.Parameters.Add("@tripId", SqlDbType.UniqueIdentifier).Value = tripId;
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

    public async Task<ProfileResponse> UpdateProfileAsync(
        Guid userId,
        ProfileUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var fullName = request.FullName?.Trim();
        var phone = PassengerSignUpValidation.NormalizePhone(request.PhoneNumber);
        if (string.IsNullOrWhiteSpace(fullName) ||
            fullName.Length is < 2 or > 100 ||
            phone.Length is < 7 or > 20)
        {
            throw new ArgumentException("Enter a name and a valid phone number.");
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE dbo.Users
            SET full_name = @fullName, phone_number = @phone, updated_at = SYSUTCDATETIME()
            WHERE user_id = @userId;
            """;
        command.Parameters.Add("@fullName", SqlDbType.NVarChar, 100).Value = fullName;
        command.Parameters.Add("@phone", SqlDbType.VarChar, 20).Value = phone;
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

    private static async Task<DriverAssignmentResponse> GetDriverAssignmentAsync(
        SqlConnection connection,
        Guid driverId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT b.bus_id, b.bus_name, b.model, b.bus_level, b.seat_capacity,
                   r.route_id, r.origin, r.destination, r.base_price
            FROM dbo.DriverAssignments a
            INNER JOIN dbo.Buses b ON b.bus_id = a.bus_id
            INNER JOIN dbo.Routes r ON r.route_id = a.route_id
            WHERE a.driver_id = @driverId;
            """;
        command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new BookingNotFoundException("No bus and route are assigned to this driver.");
        }

        return new DriverAssignmentResponse(
            reader.GetInt32(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.GetString(3),
            reader.GetInt32(4),
            reader.GetInt32(5),
            reader.GetString(6),
            reader.GetString(7),
            reader.GetDecimal(8));
    }

    private static async Task<IReadOnlyList<PassengerManifestEntry>> GetPassengerManifestAsync(
        SqlConnection connection,
        Guid tripId,
        CancellationToken cancellationToken)
    {
        var passengers = new List<PassengerManifestEntry>();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.full_name, u.phone_number, r.seat_number, t.ticket_number
            FROM dbo.SeatReservations r
            INNER JOIN dbo.Users u ON u.user_id = r.passenger_id
            INNER JOIN dbo.Tickets t ON t.reservation_id = r.reservation_id
            WHERE r.trip_id = @tripId AND r.status = 'Paid'
            ORDER BY r.seat_number;
            """;
        command.Parameters.Add("@tripId", SqlDbType.UniqueIdentifier).Value = tripId;
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            passengers.Add(new PassengerManifestEntry(
                reader.GetString(0),
                reader.GetString(1),
                reader.GetInt32(2),
                reader.GetString(3)));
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
            UPDATE dbo.SeatReservations
            SET status = 'Expired', reserved_until = NULL, updated_at = SYSUTCDATETIME()
            WHERE status = 'PendingPayment' AND reserved_until <= SYSUTCDATETIME();
            DELETE FROM dbo.SeatOccupancies
            WHERE occupancy_status = 'Held' AND reserved_until <= SYSUTCDATETIME();
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    private static void AddFareParameter(SqlCommand command, decimal fare)
    {
        var parameter = command.Parameters.Add("@fare", SqlDbType.Decimal);
        parameter.Precision = 10;
        parameter.Scale = 2;
        parameter.Value = fare;
    }
}
