using System.Globalization;
using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.EntityFrameworkCore;

namespace BusTicketBooking.API.Services;

public sealed partial class DesktopDataService
{
    public async Task<IReadOnlyList<TripRecordDto>> GetTripsAsync(CancellationToken cancellationToken)
    {
        var trips = await context.Trips.AsNoTracking()
            .Include(trip => trip.Route).Include(trip => trip.Bus).Include(trip => trip.Driver).ThenInclude(driver => driver.User)
            .Include(trip => trip.TripSeats).Include(trip => trip.DriverAssignment)
            .OrderByDescending(trip => trip.DepartureTime).ToListAsync(cancellationToken);
        return trips.Select(ToTripDto).ToList();
    }

    public async Task<ServiceResult<TripRecordDto>> CreateTripAsync(
        TripRecordDto dto,
        string? createdBy,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(createdBy, out var createdById))
            return Failure<TripRecordDto>(StatusCodes.Status401Unauthorized, "The authenticated user identifier is invalid.");
        var route = await FindRouteAsync(dto.RouteCode, cancellationToken);
        var bus = await context.Buses.Include(item => item.BusLevel)
            .FirstOrDefaultAsync(item => item.PlateNumber == dto.BusPlateNumber.Trim(), cancellationToken);
        var driver = await FindDriverAsync(dto.DriverUsername, dto.DriverName, cancellationToken);
        if (route is null) return Failure<TripRecordDto>(StatusCodes.Status400BadRequest, "Select a valid route.");
        if (bus is null) return Failure<TripRecordDto>(StatusCodes.Status400BadRequest, "Select a valid bus.");
        if (driver is null) return Failure<TripRecordDto>(StatusCodes.Status400BadRequest, "Select an active driver account.");
        if (dto.Fare <= 0) return Failure<TripRecordDto>(StatusCodes.Status400BadRequest, "Trip fare must be greater than zero.");
        if (!TryNormalizeTripStatus(dto.Status, out var tripStatus))
            return Failure<TripRecordDto>(StatusCodes.Status400BadRequest, "Trip status is not supported by the database schema.");
        if (!TryParseTripTimes(dto, route, out var departure, out var arrival, out var timeError))
            return Failure<TripRecordDto>(StatusCodes.Status400BadRequest, timeError!);
        if (await context.Trips.AnyAsync(trip =>
                trip.BusId == bus.BusId && trip.DepartureTime < arrival && trip.ExpectedArrival > departure,
                cancellationToken))
            return Failure<TripRecordDto>(StatusCodes.Status409Conflict, "The bus already has a trip during that time.");
        if (tripStatus is "Scheduled" or "Boarding" or "Started" or "Delayed" &&
            await context.Trips.AnyAsync(trip =>
                trip.DriverId == driver.DriverId &&
                (trip.TripStatus == "Scheduled" || trip.TripStatus == "Boarding" || trip.TripStatus == "Started" || trip.TripStatus == "Delayed"),
                cancellationToken))
            return Failure<TripRecordDto>(StatusCodes.Status409Conflict, "One driver can only have 1 active trip at a time.");

        var assignment = await context.DriverAssignments.FirstOrDefaultAsync(
            item => item.BusId == bus.BusId || item.DriverId == driver.DriverId,
            cancellationToken);
        if (assignment is not null &&
            (assignment.BusId != bus.BusId || assignment.DriverId != driver.DriverId || assignment.RouteId != route.RouteId))
            return Failure<TripRecordDto>(StatusCodes.Status409Conflict, "The bus or driver is already assigned. Update the existing assignment first.");

        bus.DriverId = driver.DriverId;
        if (assignment is null)
        {
            assignment = new DriverAssignment
            {
                DriverId = driver.DriverId,
                BusId = bus.BusId,
                RouteId = route.RouteId,
                PricePerSeat = dto.Fare,
                AssignedAt = DateTime.UtcNow,
                Driver = driver,
                Bus = bus,
                BusNavigation = bus,
                Route = route
            };
            context.DriverAssignments.Add(assignment);
        }
        else if (dto.Fare > 0)
        {
            assignment.PricePerSeat = dto.Fare;
        }

        var trip = new Trip
        {
            RouteId = route.RouteId,
            BusId = bus.BusId,
            DriverId = driver.DriverId,
            CreatedBy = createdById,
            DepartureTime = departure,
            ExpectedArrival = arrival,
            TripStatus = tripStatus,
            CreatedAt = DateTime.UtcNow,
            DriverAssignment = assignment
        };
        context.Trips.Add(trip);
        await context.SaveChangesAsync(cancellationToken);
        for (var seat = 1; seat <= bus.SeatCapacity; seat++)
        {
            context.TripSeats.Add(new TripSeat
            {
                TripId = trip.TripId,
                SeatNumber = seat.ToString(CultureInfo.InvariantCulture),
                SeatStatus = "Available"
            });
        }
        await context.SaveChangesAsync(cancellationToken);
        await LoadTripAsync(trip, cancellationToken);
        return Success(ToTripDto(trip), StatusCodes.Status201Created, "Trip created.");
    }

    public async Task<ServiceResult<TripRecordDto>> UpdateTripAsync(string code, TripRecordDto dto, CancellationToken cancellationToken)
    {
        var trip = await FindTripAsync(code, cancellationToken);
        if (trip is null) return Failure<TripRecordDto>(StatusCodes.Status404NotFound, "Trip not found.");
        var route = await FindRouteAsync(dto.RouteCode, cancellationToken);
        var bus = await context.Buses.FirstOrDefaultAsync(item => item.PlateNumber == dto.BusPlateNumber.Trim(), cancellationToken);
        var driver = await FindDriverAsync(dto.DriverUsername, dto.DriverName, cancellationToken);
        if (route is null || bus is null || driver is null)
            return Failure<TripRecordDto>(StatusCodes.Status400BadRequest, "Select a valid route, bus, and active driver.");
        if (route.RouteId != trip.RouteId || bus.BusId != trip.BusId || driver.DriverId != trip.DriverId)
            return Failure<TripRecordDto>(StatusCodes.Status409Conflict, "A trip's route, bus, and driver assignment cannot be changed after creation.");
        if (!TryNormalizeTripStatus(dto.Status, out var tripStatus))
            return Failure<TripRecordDto>(StatusCodes.Status400BadRequest, "Trip status is not supported by the database schema.");
        if (await context.Bookings.AnyAsync(booking => booking.TripId == trip.TripId, cancellationToken))
            return Failure<TripRecordDto>(StatusCodes.Status409Conflict, "A trip with bookings cannot be rescheduled.");
        if (!TryParseTripTimes(dto, trip.Route, out var departure, out var arrival, out var timeError))
            return Failure<TripRecordDto>(StatusCodes.Status400BadRequest, timeError!);
        trip.DepartureTime = departure;
        trip.ExpectedArrival = arrival;
        trip.TripStatus = tripStatus;
        await context.SaveChangesAsync(cancellationToken);
        await LoadTripAsync(trip, cancellationToken);
        return Success(ToTripDto(trip), StatusCodes.Status200OK, "Trip updated.");
    }

    public async Task<ServiceResult<TripRecordDto>> UpdateTripStatusAsync(string code, string status, CancellationToken cancellationToken)
    {
        var trip = await FindTripAsync(code, cancellationToken);
        if (trip is null) return Failure<TripRecordDto>(StatusCodes.Status404NotFound, "Trip not found.");
        if (!TryNormalizeTripStatus(status, out var tripStatus))
            return Failure<TripRecordDto>(StatusCodes.Status400BadRequest, "Trip status is not supported by the database schema.");
        trip.TripStatus = tripStatus;
        await context.SaveChangesAsync(cancellationToken);
        await LoadTripAsync(trip, cancellationToken);
        return Success(ToTripDto(trip), StatusCodes.Status200OK, "Trip status updated.");
    }

    public async Task<ServiceResult<object?>> DeleteTripAsync(string code, CancellationToken cancellationToken)
    {
        var trip = await FindTripAsync(code, cancellationToken);
        if (trip is null) return Failure<object?>(StatusCodes.Status404NotFound, "Trip not found.");
        if (await context.Bookings.AnyAsync(booking => booking.TripId == trip.TripId, cancellationToken))
            return Failure<object?>(StatusCodes.Status409Conflict, "A trip with bookings cannot be deleted. Cancel it instead.");
        var seats = await context.TripSeats.Where(seat => seat.TripId == trip.TripId).ToListAsync(cancellationToken);
        context.TripSeats.RemoveRange(seats);
        context.Trips.Remove(trip);
        if (trip.DriverAssignment is not null &&
            !await context.Trips.AnyAsync(item =>
                item.TripId != trip.TripId &&
                item.DriverId == trip.DriverId &&
                item.BusId == trip.BusId &&
                item.RouteId == trip.RouteId,
                cancellationToken))
        {
            context.DriverAssignments.Remove(trip.DriverAssignment);
        }
        await context.SaveChangesAsync(cancellationToken);
        return Success<object?>(null, StatusCodes.Status204NoContent, "Trip deleted.");
    }
}
