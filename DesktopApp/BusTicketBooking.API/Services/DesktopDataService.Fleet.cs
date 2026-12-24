using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.EntityFrameworkCore;
using SchemaRoute = BusTicket.Data.Entities.ScriptSchema.Route;

namespace BusTicketBooking.API.Services;

public sealed partial class DesktopDataService
{
    public async Task<IReadOnlyList<BusRecordDto>> GetBusesAsync(CancellationToken cancellationToken) =>
        (await context.Buses.AsNoTracking().Include(bus => bus.BusLevel).Include(bus => bus.Trips)
            .Include(bus => bus.Driver).ThenInclude(driver => driver!.User)
            .OrderBy(bus => bus.BusId).ToListAsync(cancellationToken))
        .Select(ToBusDto).ToList();

    public async Task<ServiceResult<BusRecordDto>> CreateBusAsync(BusRecordDto dto, CancellationToken cancellationToken)
    {
        if (!TryNormalizeBusStatus(dto.Status, out var busStatus))
            return Failure<BusRecordDto>(StatusCodes.Status400BadRequest, "Bus status must be Available, Maintenance, or Inactive.");
        if (await context.Buses.AnyAsync(bus => bus.PlateNumber == dto.PlateNumber.Trim(), cancellationToken))
            return Failure<BusRecordDto>(StatusCodes.Status409Conflict, "That plate number is already registered.");
        var level = await ResolveBusLevelAsync(dto.BusType, cancellationToken);
        if (level is null)
            return Failure<BusRecordDto>(StatusCodes.Status400BadRequest, "Select a configured bus level.");
        var driver = await FindDriverAsync(dto.DriverEmail, null, cancellationToken);
        if (driver is null)
            return Failure<BusRecordDto>(StatusCodes.Status400BadRequest, "Select an active driver account.");
        if (await context.Buses.AnyAsync(bus => bus.DriverId == driver.DriverId, cancellationToken))
            return Failure<BusRecordDto>(StatusCodes.Status409Conflict, "This driver is already assigned to another bus. Register or select an unassigned active driver.");
        var licenseNumber = EmptyToNull(dto.RegistrationInfo);
        if (licenseNumber is not null &&
            await context.Buses.AnyAsync(bus => bus.LicenseNumber == licenseNumber, cancellationToken))
            return Failure<BusRecordDto>(StatusCodes.Status409Conflict, "That registration / license number is already assigned to another bus.");

        var bus = new Bus
        {
            BusLevelId = level.BusLevelId,
            DriverId = driver.DriverId,
            Driver = driver,
            PlateNumber = dto.PlateNumber.Trim(),
            BusName = dto.BusCode.Trim(),
            BusModel = EmptyToNull(dto.Model),
            Manufacturer = EmptyToNull(dto.Manufacturer),
            ManufacturerYear = dto.RegistrationDate == default ? null : (short?)dto.RegistrationDate.Year,
            BusType = EmptyToNull(dto.BusType),
            Status = busStatus,
            SeatCapacity = dto.Capacity,
            LicenseNumber = licenseNumber,
            CreatedAt = DateTime.UtcNow
        };
        context.Buses.Add(bus);
        await context.SaveChangesAsync(cancellationToken);
        bus.BusLevel = level;
        bus.Driver = driver;
        return Success(ToBusDto(bus), StatusCodes.Status201Created, "Bus created.");
    }

    public async Task<ServiceResult<BusRecordDto>> UpdateBusAsync(string code, BusRecordDto dto, CancellationToken cancellationToken)
    {
        if (!TryNormalizeBusStatus(dto.Status, out var busStatus))
            return Failure<BusRecordDto>(StatusCodes.Status400BadRequest, "Bus status must be Available, Maintenance, or Inactive.");
        var bus = await FindBusAsync(code, cancellationToken);
        if (bus is null) return Failure<BusRecordDto>(StatusCodes.Status404NotFound, "Bus not found.");
        if (await context.Buses.AnyAsync(item => item.BusId != bus.BusId && item.PlateNumber == dto.PlateNumber.Trim(), cancellationToken))
            return Failure<BusRecordDto>(StatusCodes.Status409Conflict, "That plate number is already registered.");

        var level = await ResolveBusLevelAsync(dto.BusType, cancellationToken);
        if (level is null) return Failure<BusRecordDto>(StatusCodes.Status400BadRequest, "Select a configured bus level.");
        var driver = await FindDriverAsync(dto.DriverEmail, null, cancellationToken);
        if (driver is null) return Failure<BusRecordDto>(StatusCodes.Status400BadRequest, "Select an active driver account.");
        if (await context.Buses.AnyAsync(item => item.BusId != bus.BusId && item.DriverId == driver.DriverId, cancellationToken))
            return Failure<BusRecordDto>(StatusCodes.Status409Conflict, "This driver is already assigned to another bus. Select an unassigned active driver.");
        var licenseNumber = EmptyToNull(dto.RegistrationInfo);
        if (licenseNumber is not null &&
            await context.Buses.AnyAsync(item => item.BusId != bus.BusId && item.LicenseNumber == licenseNumber, cancellationToken))
            return Failure<BusRecordDto>(StatusCodes.Status409Conflict, "That registration / license number is already assigned to another bus.");
        if (bus.DriverId != driver.DriverId &&
            await context.Trips.AnyAsync(trip => trip.BusId == bus.BusId, cancellationToken))
            return Failure<BusRecordDto>(StatusCodes.Status409Conflict, "A bus used by a trip cannot be reassigned to another driver.");
        bus.BusLevelId = level.BusLevelId;
        bus.DriverId = driver.DriverId;
        bus.Driver = driver;
        bus.PlateNumber = dto.PlateNumber.Trim();
        bus.BusModel = EmptyToNull(dto.Model);
        bus.Manufacturer = EmptyToNull(dto.Manufacturer);
        bus.ManufacturerYear = dto.RegistrationDate == default ? null : (short?)dto.RegistrationDate.Year;
        bus.BusType = EmptyToNull(dto.BusType);
        bus.Status = busStatus;
        bus.SeatCapacity = dto.Capacity;
        bus.LicenseNumber = licenseNumber;
        await context.SaveChangesAsync(cancellationToken);
        await context.Entry(bus).Reference(item => item.BusLevel).LoadAsync(cancellationToken);
        await context.Entry(bus).Reference(item => item.Driver).Query().Include(item => item!.User).LoadAsync(cancellationToken);
        return Success(ToBusDto(bus), StatusCodes.Status200OK, "Bus updated.");
    }

    public async Task<ServiceResult<object?>> DeleteBusAsync(string code, CancellationToken cancellationToken)
    {
        var bus = await FindBusAsync(code, cancellationToken);
        if (bus is null) return Failure<object?>(StatusCodes.Status404NotFound, "Bus not found.");
        if (await context.Trips.AnyAsync(trip => trip.BusId == bus.BusId, cancellationToken) ||
            await context.DriverAssignments.AnyAsync(item => item.BusId == bus.BusId, cancellationToken))
            return Failure<object?>(StatusCodes.Status409Conflict, "A bus assigned to a driver or trip cannot be deleted. Deactivate it instead.");
        context.Buses.Remove(bus);
        await context.SaveChangesAsync(cancellationToken);
        return Success<object?>(null, StatusCodes.Status204NoContent, "Bus deleted.");
    }

    public async Task<IReadOnlyList<RouteRecordDto>> GetRoutesAsync(CancellationToken cancellationToken)
    {
        var routes = await context.Routes.AsNoTracking().Include(route => route.DriverAssignments)
            .OrderBy(route => route.RouteId).ToListAsync(cancellationToken);
        return routes.Select(ToRouteDto).ToList();
    }

    public async Task<ServiceResult<RouteRecordDto>> CreateRouteAsync(RouteRecordDto dto, CancellationToken cancellationToken)
    {
        var route = new SchemaRoute
        {
            RouteName = dto.RouteName.Trim(),
            Origin = dto.Source.Trim(),
            Destination = dto.Destination.Trim(),
            DistanceKm = dto.DistanceKm > 0 ? dto.DistanceKm : null,
            EstimatedDurationMinutes = ParseDurationMinutes(dto.EstimatedTime),
            Description = EmptyToNull(dto.Description),
            CreatedAt = DateTime.UtcNow
        };
        if (route.Origin.Equals(route.Destination, StringComparison.OrdinalIgnoreCase))
            return Failure<RouteRecordDto>(StatusCodes.Status400BadRequest, "Origin and destination must be different.");
        context.Routes.Add(route);
        await context.SaveChangesAsync(cancellationToken);
        route.DriverAssignments = [];
        return Success(ToRouteDto(route), StatusCodes.Status201Created, "Route created.");
    }

    public async Task<ServiceResult<RouteRecordDto>> UpdateRouteAsync(string code, RouteRecordDto dto, CancellationToken cancellationToken)
    {
        var route = await FindRouteAsync(code, cancellationToken);
        if (route is null) return Failure<RouteRecordDto>(StatusCodes.Status404NotFound, "Route not found.");
        if (dto.Source.Trim().Equals(dto.Destination.Trim(), StringComparison.OrdinalIgnoreCase))
            return Failure<RouteRecordDto>(StatusCodes.Status400BadRequest, "Origin and destination must be different.");
        route.RouteName = dto.RouteName.Trim();
        route.Origin = dto.Source.Trim();
        route.Destination = dto.Destination.Trim();
        route.DistanceKm = dto.DistanceKm > 0 ? dto.DistanceKm : null;
        route.EstimatedDurationMinutes = ParseDurationMinutes(dto.EstimatedTime);
        route.Description = EmptyToNull(dto.Description);
        await context.SaveChangesAsync(cancellationToken);
        await context.Entry(route).Collection(item => item.DriverAssignments).LoadAsync(cancellationToken);
        return Success(ToRouteDto(route), StatusCodes.Status200OK, "Route updated.");
    }

    public async Task<ServiceResult<object?>> DeleteRouteAsync(string code, CancellationToken cancellationToken)
    {
        var route = await FindRouteAsync(code, cancellationToken);
        if (route is null) return Failure<object?>(StatusCodes.Status404NotFound, "Route not found.");
        if (await context.Trips.AnyAsync(trip => trip.RouteId == route.RouteId, cancellationToken) ||
            await context.DriverAssignments.AnyAsync(item => item.RouteId == route.RouteId, cancellationToken))
            return Failure<object?>(StatusCodes.Status409Conflict, "A route used by a trip or driver assignment cannot be deleted.");
        context.Routes.Remove(route);
        await context.SaveChangesAsync(cancellationToken);
        return Success<object?>(null, StatusCodes.Status204NoContent, "Route deleted.");
    }
}
