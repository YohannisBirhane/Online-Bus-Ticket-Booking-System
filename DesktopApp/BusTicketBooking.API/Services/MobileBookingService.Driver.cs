using System.Data;
using BusBooking.Api.Contracts;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed partial class MobileBookingService
{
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
}
