using System.Data;
using BusBooking.Api.Contracts;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed partial class MobileBookingService
{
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
}
