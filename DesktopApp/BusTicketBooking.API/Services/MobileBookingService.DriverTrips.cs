using System.Data;
using BusTicketBooking.API.DTOs;
using Microsoft.Data.SqlClient;

namespace BusTicketBooking.API.Services;

public sealed partial class MobileBookingService
{
    public async Task<DriverTripResponse> CreateTripAsync(
        Guid userId,
        CreateTripRequest request,
        CancellationToken cancellationToken)
    {
        if (request.ExpectedArrival <= request.DepartureTime)
        {
            throw new ArgumentException("Expected arrival time must be after departure time.");
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);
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
                WHERE driver_id = @driverId AND trip_status IN ('Scheduled', 'Boarding', 'Started', 'Delayed');
                """;
            checkCmd.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;
            if (Convert.ToInt32(await checkCmd.ExecuteScalarAsync(cancellationToken)) > 0)
            {
                throw new BookingConflictException("You already have an active trip. One driver can only create and hold 1 active trip at a time.");
            }
        }

        var assignment = await GetDriverAssignmentAsync(connection, driverId, cancellationToken);

        await using (var routeTripCheck = connection.CreateCommand())
        {
            routeTripCheck.CommandText = """
                SELECT COUNT(*) FROM dbo.Trips
                WHERE route_id = @routeId AND trip_status IN ('Scheduled', 'Boarding', 'Started', 'Delayed');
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
        await using var connection = await OpenConnectionAsync(cancellationToken);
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
                       (SELECT COUNT(*) FROM dbo.TripSeats ts WHERE ts.trip_id = t.trip_id AND ts.seat_status <> 'Booked') AS seats_unsold,
                       t.route_id
                FROM dbo.Trips t WITH (UPDLOCK)
                INNER JOIN dbo.Buses b ON b.bus_id = t.bus_id
                WHERE t.trip_id = @tripId AND t.driver_id = @driverId;
                """;
            command.Parameters.Add("@tripId", SqlDbType.BigInt).Value = tripId;
            command.Parameters.Add("@driverId", SqlDbType.UniqueIdentifier).Value = driverId;

            string? status;
            int seatsUnsold;
            long tripRouteId;
            await using (var reader = await command.ExecuteReaderAsync(cancellationToken))
            {
                if (!await reader.ReadAsync(cancellationToken))
                {
                    throw new BookingNotFoundException("That trip was not found for this driver.");
                }
                status = reader.GetString(0);
                seatsUnsold = reader.GetInt32(2);
                tripRouteId = reader.GetInt64(3);
            }

            if (status is "Cancelled" or "Completed" or "Archived")
            {
                throw new BookingConflictException($"This trip is already {status.ToLowerInvariant()}.");
            }

            if (seatsUnsold > 0)
            {
                throw new BookingConflictException($"You can only delete this trip after ALL seats/tickets are sold. Currently, {seatsUnsold} seat(s) are not sold yet.");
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

            await CompleteDriverLineupAsync(connection, transaction, driverId, tripRouteId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }
}
