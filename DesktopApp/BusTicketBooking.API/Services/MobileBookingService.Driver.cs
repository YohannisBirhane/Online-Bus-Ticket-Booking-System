using System.Data;
using BusTicketBooking.API.DTOs;
using Microsoft.Data.SqlClient;

namespace BusTicketBooking.API.Services;

public sealed partial class MobileBookingService
{
    public async Task<DriverDashboardResponse> GetDriverDashboardAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        await ExpirePendingReservationsAsync(connection, null, cancellationToken);

        var profile = await GetProfileAsync(connection, userId, cancellationToken);
        var driverId = await GetDriverIdAsync(connection, userId, cancellationToken);
        var assignment = await GetDriverAssignmentAsync(connection, driverId, cancellationToken);
        var lineup = await GetDriverLineupStatusAsync(connection, driverId, cancellationToken);
        var trips = new List<DriverTripResponse>();

        await using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT t.trip_id, r.origin, r.destination, COALESCE(b.bus_name, 'Bus ' + b.plate_number), bl.level_name,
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
            WHERE t.driver_id = @driverId AND t.trip_status IN ('Scheduled', 'Boarding', 'Started', 'Delayed')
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
                null,
                trip.SeatsAvailable,
                await GetPassengerManifestAsync(connection, trip.TripId, cancellationToken)));
        }

        return new DriverDashboardResponse(profile, assignment, trips, lineup);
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
                   CASE WHEN tk.ticket_status IN ('Used', 'Scanned') THEN CAST(1 AS bit) ELSE CAST(0 AS bit) END AS is_boarded,
                   (
                       SELECT COUNT(*) FROM dbo.BookingSeats bs3
                       INNER JOIN dbo.Bookings b3 ON b3.booking_id = bs3.booking_id
                       INNER JOIN dbo.Tickets tk3 ON tk3.booking_seat_id = bs3.booking_seat_id
                       WHERE b3.trip_id = @tripId AND b3.passenger_id = u.user_id AND tk3.ticket_status IN ('Issued', 'Used', 'Scanned')
                   ) AS total_seats
            FROM dbo.Tickets tk
            INNER JOIN dbo.BookingSeats bs ON bs.booking_seat_id = tk.booking_seat_id
            INNER JOIN dbo.TripSeats ts ON ts.trip_seat_id = bs.trip_seat_id
            INNER JOIN dbo.Bookings bk ON bk.booking_id = bs.booking_id
            INNER JOIN dbo.Users u ON u.user_id = bk.passenger_id
            WHERE bk.trip_id = @tripId AND tk.ticket_status IN ('Issued', 'Used', 'Scanned')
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
                reader.GetBoolean(4),
                reader.GetInt32(5)));
        }

        return passengers;
    }
}
