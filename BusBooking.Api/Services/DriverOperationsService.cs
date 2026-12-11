using System.Data;
using BusBooking.Api.Contracts;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed class DriverOperationsService(string connectionString)
{
    public async Task<DriverAssignmentSummary?> GetAssignmentSummaryAsync(
        SqlConnection connection,
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.full_name, u.phone_number, u.email,
                   b.license_number, b.license_expiry, b.plate_number, b.bus_name,
                   bl.level_name, b.seat_capacity, r.origin, r.destination,
                   da.price_per_seat, r.estimated_duration_minutes
            FROM dbo.Drivers AS d
            INNER JOIN dbo.Users AS u ON u.user_id = d.user_id
            INNER JOIN dbo.DriverAssignments AS da ON da.driver_id = d.driver_id
            INNER JOIN dbo.Buses AS b ON b.bus_id = da.bus_id AND b.driver_id = da.driver_id
            INNER JOIN dbo.BusLevels AS bl ON bl.bus_level_id = b.bus_level_id
            INNER JOIN dbo.Routes AS r ON r.route_id = da.route_id
            WHERE d.user_id = @userId
              AND d.driver_status = 'Active'
              AND u.account_status = 'Active';
            """;
        command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new DriverAssignmentSummary(
            reader.GetString(0),
            reader.GetString(1),
            reader.GetString(2),
            reader.IsDBNull(3) ? "" : reader.GetString(3),
            reader.IsDBNull(4) ? null : reader.GetDateTime(4),
            reader.GetString(5),
            reader.IsDBNull(6) ? null : reader.GetString(6),
            reader.GetString(7),
            reader.GetInt32(8),
            reader.GetString(9),
            reader.GetString(10),
            reader.GetDecimal(11),
            reader.IsDBNull(12) ? null : reader.GetInt32(12));
    }

    public async Task<DriverWorkspaceResponse?> GetWorkspaceAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        Guid driverId;
        DriverAssignmentSummary? assignment;
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT d.driver_id, u.full_name, u.phone_number, u.email,
                       b.license_number, b.license_expiry, b.plate_number, b.bus_name,
                       bl.level_name, b.seat_capacity, r.origin, r.destination,
                       da.price_per_seat, r.estimated_duration_minutes
                FROM dbo.Drivers AS d
                INNER JOIN dbo.Users AS u ON u.user_id = d.user_id
                LEFT JOIN dbo.DriverAssignments AS da ON da.driver_id = d.driver_id
                LEFT JOIN dbo.Buses AS b ON b.bus_id = da.bus_id AND b.driver_id = da.driver_id
                LEFT JOIN dbo.BusLevels AS bl ON bl.bus_level_id = b.bus_level_id
                LEFT JOIN dbo.Routes AS r ON r.route_id = da.route_id
                WHERE d.user_id = @userId
                  AND d.driver_status = 'Active'
                  AND u.account_status = 'Active';
                """;
            command.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            driverId = reader.GetGuid(0);
            assignment = reader.IsDBNull(4)
                ? null
                : new DriverAssignmentSummary(
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.IsDBNull(5) ? null : reader.GetDateTime(5),
                    reader.GetString(6),
                    reader.IsDBNull(7) ? null : reader.GetString(7),
                    reader.GetString(8),
                    reader.GetInt32(9),
                    reader.GetString(10),
                    reader.GetString(11),
                    reader.GetDecimal(12),
                    reader.IsDBNull(13) ? null : reader.GetInt32(13));
        }

        // Expire any stale 1-minute seat holds before computing live availability
        await ExpireExpiredHoldsAsync(connection, cancellationToken);

        var passengerGroups = await GetPassengerGroupsAsync(connection, driverId, cancellationToken);
        var feedbackGroups = await GetFeedbackGroupsAsync(connection, driverId, cancellationToken);
        var trips = new List<DriverTripSummary>();
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT t.trip_id, r.origin, r.destination,
                       COALESCE(b.bus_name, b.plate_number) AS bus_name,
                       b.plate_number,
                       COALESCE(da.price_per_seat, 0) AS price_per_seat,
                       t.departure_time, t.expected_arrival, t.trip_status,
                       COUNT(ts.trip_seat_id) AS seat_capacity,
                       SUM(CASE WHEN ts.seat_status = 'Booked' THEN 1 ELSE 0 END) AS tickets_sold,
                       SUM(CASE WHEN ts.seat_status = 'Held'
                                 AND ts.hold_expires_at > SYSUTCDATETIME()
                                THEN 1 ELSE 0 END) AS seats_held,
                       SUM(CASE WHEN ts.seat_status = 'Available'
                                 OR (ts.seat_status = 'Held'
                                     AND (ts.hold_expires_at IS NULL
                                          OR ts.hold_expires_at <= SYSUTCDATETIME()))
                                THEN 1 ELSE 0 END) AS seats_remaining
                FROM dbo.Trips AS t
                INNER JOIN dbo.Routes AS r ON r.route_id = t.route_id
                INNER JOIN dbo.Buses AS b ON b.bus_id = t.bus_id
                LEFT JOIN dbo.DriverAssignments AS da
                    ON da.driver_id = t.driver_id AND da.bus_id = t.bus_id AND da.route_id = t.route_id
                LEFT JOIN dbo.TripSeats AS ts ON ts.trip_id = t.trip_id
                WHERE t.driver_id = @driverId
                  AND t.trip_status <> 'Archived'
                GROUP BY t.trip_id, r.origin, r.destination, b.bus_name, b.plate_number,
                         da.price_per_seat, t.departure_time, t.expected_arrival, t.trip_status
                ORDER BY t.departure_time;
                """;
            command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var tripId = reader.GetInt64(0);
                var tripFeedbacks = feedbackGroups.TryGetValue(tripId, out var fbList)
                    ? fbList
                    : [];
                var avgRating = tripFeedbacks.Count > 0
                    ? Math.Round(tripFeedbacks.Average(f => f.Rating), 1)
                    : 0.0;

                trips.Add(new DriverTripSummary(
                    tripId,
                    reader.GetString(1),
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    reader.GetDecimal(5),
                    DateTime.SpecifyKind(reader.GetDateTime(6), DateTimeKind.Utc),
                    DateTime.SpecifyKind(reader.GetDateTime(7), DateTimeKind.Utc),
                    reader.GetString(8),
                    reader.GetInt32(9),
                    reader.IsDBNull(12) ? 0 : reader.GetInt32(12),
                    reader.IsDBNull(11) ? 0 : reader.GetInt32(11),
                    reader.IsDBNull(10) ? 0 : reader.GetInt32(10),
                    avgRating,
                    tripFeedbacks.Count,
                    passengerGroups.TryGetValue(tripId, out var passengers)
                        ? passengers
                        : [],
                    tripFeedbacks));
            }
        }

        return new DriverWorkspaceResponse(assignment, trips);
    }

    public async Task<long> CreateTripAsync(
        Guid userId,
        DateTimeOffset departureTime,
        DateTimeOffset expectedArrival,
        CancellationToken cancellationToken)
    {
        if (departureTime <= DateTimeOffset.UtcNow || expectedArrival <= departureTime)
        {
            throw new InvalidTripTimeException();
        }

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            Guid driverId;
            long busId;
            long routeId;
            int seatCapacity;
            string origin;
            string destination;
            await using (var assignmentCommand = connection.CreateCommand())
            {
                assignmentCommand.Transaction = transaction;
                assignmentCommand.CommandText = """
                    SELECT d.driver_id, b.bus_id, da.route_id, b.seat_capacity,
                           r.origin, r.destination
                    FROM dbo.Drivers AS d
                    INNER JOIN dbo.DriverAssignments AS da ON da.driver_id = d.driver_id
                    INNER JOIN dbo.Buses AS b ON b.bus_id = da.bus_id AND b.driver_id = da.driver_id
                    INNER JOIN dbo.Routes AS r ON r.route_id = da.route_id
                    INNER JOIN dbo.Users AS u ON u.user_id = d.user_id
                    WHERE d.user_id = @userId
                      AND d.driver_status = 'Active'
                      AND u.account_status = 'Active'
                      AND b.status = 'Available'
                      AND b.license_number IS NOT NULL
                      AND b.license_expiry >= CAST(SYSUTCDATETIME() AS date);
                    """;
                assignmentCommand.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;

                await using var reader = await assignmentCommand.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new DriverAssignmentUnavailableException();
                }

                driverId = reader.GetGuid(0);
                busId = reader.GetInt64(1);
                routeId = reader.GetInt64(2);
                seatCapacity = reader.GetInt32(3);
                origin = reader.GetString(4);
                destination = reader.GetString(5);
            }

            long tripId;
            await using (var tripCommand = connection.CreateCommand())
            {
                tripCommand.Transaction = transaction;
                tripCommand.CommandText = """
                    INSERT INTO dbo.Trips
                        (route_id, bus_id, driver_id, created_by, departure_time,
                         expected_arrival, trip_status)
                    OUTPUT INSERTED.trip_id
                    VALUES
                        (@routeId, @busId, @driverId, @userId, @departureTime,
                         @expectedArrival, 'Scheduled');
                    """;
                tripCommand.Parameters.Add("@routeId", SqlDbType.BigInt).Value = routeId;
                tripCommand.Parameters.Add("@busId", SqlDbType.BigInt).Value = busId;
                tripCommand.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
                tripCommand.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;
                tripCommand.Parameters.Add("@departureTime", SqlDbType.DateTime2).Value =
                    departureTime.UtcDateTime;
                tripCommand.Parameters.Add("@expectedArrival", SqlDbType.DateTime2).Value =
                    expectedArrival.UtcDateTime;
                tripId = (long)(await tripCommand.ExecuteScalarAsync(cancellationToken)
                    ?? throw new InvalidOperationException("The trip row was not returned after insert."));
            }

            await using (var seatsCommand = connection.CreateCommand())
            {
                seatsCommand.Transaction = transaction;
                seatsCommand.CommandText = """
                    ;WITH SeatNumbers AS
                    (
                        SELECT 1 AS seat_number
                        UNION ALL
                        SELECT seat_number + 1
                        FROM SeatNumbers
                        WHERE seat_number < @seatCapacity
                    )
                    INSERT INTO dbo.TripSeats (trip_id, seat_number)
                    SELECT @tripId, CONVERT(varchar(10), seat_number)
                    FROM SeatNumbers
                    OPTION (MAXRECURSION 200);
                    """;
                seatsCommand.Parameters.Add("@seatCapacity", SqlDbType.Int).Value = seatCapacity;
                seatsCommand.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                await seatsCommand.ExecuteNonQueryAsync(cancellationToken);
            }

            await NotificationsAndFeedbackService.InsertNotificationAsync(
                connection,
                transaction,
                userId,
                "Trip Scheduled",
                $"Trip #{tripId} ({origin} to {destination}) scheduled with {seatCapacity} seats.",
                "Trip",
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);
            return tripId;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task ArchiveSoldOutTripAsync(
        Guid userId,
        long tripId,
        CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(
            IsolationLevel.Serializable,
            cancellationToken);

        try
        {
            int totalSeats;
            int unsoldSeats;
            await using (var checkCommand = connection.CreateCommand())
            {
                checkCommand.Transaction = transaction;
                checkCommand.CommandText = """
                    SELECT COUNT(ts.trip_seat_id),
                           SUM(CASE WHEN ts.seat_status <> 'Booked' THEN 1 ELSE 0 END)
                    FROM dbo.Trips AS t WITH (UPDLOCK, HOLDLOCK)
                    INNER JOIN dbo.Drivers AS d ON d.driver_id = t.driver_id
                    INNER JOIN dbo.Users AS u ON u.user_id = d.user_id
                    LEFT JOIN dbo.TripSeats AS ts ON ts.trip_id = t.trip_id
                    WHERE t.trip_id = @tripId
                      AND d.user_id = @userId
                      AND u.account_status = 'Active'
                      AND t.trip_status <> 'Archived'
                    GROUP BY t.trip_id;
                    """;
                checkCommand.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
                checkCommand.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = userId;

                await using var reader = await checkCommand.ExecuteReaderAsync(cancellationToken);
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new DriverTripNotFoundException();
                }

                totalSeats = reader.GetInt32(0);
                unsoldSeats = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
            }

            if (totalSeats == 0 || unsoldSeats != 0)
            {
                throw new DriverTripNotSoldOutException();
            }

            await using var archiveCommand = connection.CreateCommand();
            archiveCommand.Transaction = transaction;
            archiveCommand.CommandText = """
                UPDATE dbo.Trips
                SET trip_status = 'Archived', updated_at = SYSUTCDATETIME()
                WHERE trip_id = @tripId AND trip_status <> 'Archived';
                """;
            archiveCommand.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
            if (await archiveCommand.ExecuteNonQueryAsync(cancellationToken) != 1)
            {
                throw new DriverTripNotFoundException();
            }

            await NotificationsAndFeedbackService.InsertNotificationAsync(
                connection,
                transaction,
                userId,
                "Trip Archived",
                $"Sold-out Trip #{tripId} has been removed from your active schedule.",
                "Trip",
                cancellationToken);

            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static async Task ExpireExpiredHoldsAsync(
        SqlConnection connection,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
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

    private static async Task<Dictionary<long, List<DriverPassengerSummary>>> GetPassengerGroupsAsync(
        SqlConnection connection,
        Guid driverId,
        CancellationToken cancellationToken)
    {
        var grouped = new Dictionary<long, Dictionary<(Guid PassengerId, string BookingRef), PassengerAccumulator>>();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.trip_id, passenger.user_id, passenger.full_name,
                   passenger.phone_number, passenger.email, booking.booking_reference,
                   bookingSeat.seat_price, tripSeat.seat_number
            FROM dbo.Trips AS t
            INNER JOIN dbo.Bookings AS booking ON booking.trip_id = t.trip_id
                AND booking.booking_status = 'Confirmed'
            INNER JOIN dbo.BookingSeats AS bookingSeat ON bookingSeat.booking_id = booking.booking_id
                AND bookingSeat.booking_seat_status = 'Confirmed'
            INNER JOIN dbo.TripSeats AS tripSeat ON tripSeat.trip_seat_id =
                bookingSeat.trip_seat_id
            INNER JOIN dbo.Tickets AS ticket ON ticket.booking_seat_id =
                bookingSeat.booking_seat_id
                AND ticket.ticket_status IN ('Issued', 'Used')
            INNER JOIN dbo.Users AS passenger ON passenger.user_id = booking.passenger_id
            WHERE t.driver_id = @driverId
            ORDER BY t.trip_id, passenger.full_name, TRY_CONVERT(int, tripSeat.seat_number), tripSeat.seat_number;
            """;
        command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var tripId = reader.GetInt64(0);
            var passengerId = reader.GetGuid(1);
            var bookingRef = reader.GetString(5);
            if (!grouped.TryGetValue(tripId, out var passengers))
            {
                passengers = [];
                grouped.Add(tripId, passengers);
            }

            var key = (passengerId, bookingRef);
            if (!passengers.TryGetValue(key, out var passenger))
            {
                passenger = new PassengerAccumulator(
                    reader.GetString(2),
                    reader.GetString(3),
                    reader.GetString(4),
                    bookingRef);
                passengers.Add(key, passenger);
            }

            passenger.TotalPaid += reader.GetDecimal(6);
            passenger.Seats.Add(reader.GetString(7));
        }

        return grouped.ToDictionary(
            trip => trip.Key,
            trip => trip.Value.Select(entry => new DriverPassengerSummary(
                entry.Key.PassengerId,
                entry.Value.FullName,
                entry.Value.PhoneNumber,
                entry.Value.Email,
                entry.Value.BookingReference,
                entry.Value.Seats.Count,
                entry.Value.TotalPaid,
                string.Join(", ", entry.Value.Seats))).ToList());
    }

    private static async Task<Dictionary<long, List<TripFeedbackSummary>>> GetFeedbackGroupsAsync(
        SqlConnection connection,
        Guid driverId,
        CancellationToken cancellationToken)
    {
        var result = new Dictionary<long, List<TripFeedbackSummary>>();
        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT f.feedback_id, f.trip_id, u.full_name, f.rating, f.comment, f.created_at
            FROM dbo.Feedback AS f
            INNER JOIN dbo.Trips AS t ON t.trip_id = f.trip_id
            INNER JOIN dbo.Users AS u ON u.user_id = f.user_id
            WHERE t.driver_id = @driverId
            ORDER BY f.created_at DESC;
            """;
        command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var tripId = reader.GetInt64(1);
            if (!result.TryGetValue(tripId, out var list))
            {
                list = [];
                result[tripId] = list;
            }
            list.Add(new TripFeedbackSummary(
                reader.GetInt64(0),
                tripId,
                reader.GetString(2),
                reader.GetInt16(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                DateTime.SpecifyKind(reader.GetDateTime(5), DateTimeKind.Utc)));
        }

        return result;
    }

    private sealed class PassengerAccumulator(
        string fullName,
        string phoneNumber,
        string email,
        string bookingReference)
    {
        public string FullName { get; } = fullName;
        public string PhoneNumber { get; } = phoneNumber;
        public string Email { get; } = email;
        public string BookingReference { get; } = bookingReference;
        public decimal TotalPaid { get; set; }
        public List<string> Seats { get; } = [];
    }
}

public sealed class InvalidTripTimeException : Exception { }
public sealed class DriverAssignmentUnavailableException : Exception { }
public sealed class DriverTripNotFoundException : Exception { }
public sealed class DriverTripNotSoldOutException : Exception { }
