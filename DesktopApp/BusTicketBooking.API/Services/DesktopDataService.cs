using System.Globalization;
using BusTicket.Data.Context.ScriptSchema;
using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.EntityFrameworkCore;
using CustomerInquiryEntity = BusTicket.Data.Entities.ScriptSchema.CustomerInquiry;
using SchemaRoute = BusTicket.Data.Entities.ScriptSchema.Route;
using UserRoles = BusTicket.Data.Entities.UserRoles;

namespace BusTicketBooking.API.Services;

public interface IDesktopDataService
{
    Task<IReadOnlyList<BusRecordDto>> GetBusesAsync(CancellationToken cancellationToken);
    Task<ServiceResult<BusRecordDto>> CreateBusAsync(BusRecordDto dto, CancellationToken cancellationToken);
    Task<ServiceResult<BusRecordDto>> UpdateBusAsync(string code, BusRecordDto dto, CancellationToken cancellationToken);
    Task<ServiceResult<object?>> DeleteBusAsync(string code, CancellationToken cancellationToken);
    Task<IReadOnlyList<RouteRecordDto>> GetRoutesAsync(CancellationToken cancellationToken);
    Task<ServiceResult<RouteRecordDto>> CreateRouteAsync(RouteRecordDto dto, CancellationToken cancellationToken);
    Task<ServiceResult<RouteRecordDto>> UpdateRouteAsync(string code, RouteRecordDto dto, CancellationToken cancellationToken);
    Task<ServiceResult<object?>> DeleteRouteAsync(string code, CancellationToken cancellationToken);
    Task<IReadOnlyList<TripRecordDto>> GetTripsAsync(CancellationToken cancellationToken);
    Task<ServiceResult<TripRecordDto>> CreateTripAsync(TripRecordDto dto, string? createdBy, CancellationToken cancellationToken);
    Task<ServiceResult<TripRecordDto>> UpdateTripAsync(string code, TripRecordDto dto, CancellationToken cancellationToken);
    Task<ServiceResult<TripRecordDto>> UpdateTripStatusAsync(string code, string status, CancellationToken cancellationToken);
    Task<ServiceResult<object?>> DeleteTripAsync(string code, CancellationToken cancellationToken);
    Task<IReadOnlyList<BookingRecordDto>> GetBookingsAsync(CancellationToken cancellationToken);
    Task<IReadOnlySet<int>> GetBookedSeatsAsync(string tripCode, string? excludeBookingCode, CancellationToken cancellationToken);
    Task<ServiceResult<BookingRecordDto>> CreateBookingAsync(BookingRecordDto dto, CancellationToken cancellationToken);
    Task<ServiceResult<BookingRecordDto>> UpdateBookingAsync(string code, BookingRecordDto dto, CancellationToken cancellationToken);
    Task<ServiceResult<BookingRecordDto>> CancelBookingAsync(string code, CancellationToken cancellationToken);
    Task<ServiceResult<object?>> DeleteBookingAsync(string code, CancellationToken cancellationToken);
    Task<IReadOnlyList<TicketRecordDto>> GetTicketsAsync(Guid? issuedByUserId, CancellationToken cancellationToken);
    Task<ServiceResult<TicketRecordDto>> CreateTicketAsync(TicketRecordDto dto, Guid? issuedByUserId, CancellationToken cancellationToken);
    Task<ServiceResult<TicketRecordDto>> UpdateTicketAsync(string code, TicketRecordDto dto, Guid? officerUserId, CancellationToken cancellationToken);
    Task<ServiceResult<TicketRecordDto>> VerifyTicketAsync(VerifyTicketRequest request, string? scannedBy, CancellationToken cancellationToken);
    Task<ServiceResult<TicketRecordDto>> CancelTicketAsync(string code, Guid? officerUserId, CancellationToken cancellationToken);
    Task<ServiceResult<object?>> DeleteTicketAsync(string code, CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentRecordDto>> GetPaymentsAsync(Guid? recordedByUserId, CancellationToken cancellationToken);
    Task<ServiceResult<PaymentRecordDto>> CreatePaymentAsync(PaymentRecordDto dto, Guid? recordedByUserId, CancellationToken cancellationToken);
    Task<ServiceResult<PaymentRecordDto>> RefundPaymentAsync(string receiptNumber, string notes, Guid? officerUserId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CustomerInquiryDto>> GetInquiriesAsync(CancellationToken cancellationToken);
    Task<ServiceResult<CustomerInquiryDto>> CreateInquiryAsync(CustomerInquiryDto dto, CancellationToken cancellationToken);
    Task<ServiceResult<CustomerInquiryDto>> ResolveInquiryAsync(string code, string resolution, CancellationToken cancellationToken);
    Task<OperationalPoliciesDto> GetOperationalPoliciesAsync(CancellationToken cancellationToken);
}

public sealed class DesktopDataService(ScriptDbContext context) : IDesktopDataService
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
            LicenseNumber = EmptyToNull(dto.RegistrationInfo),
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
        bus.LicenseNumber = EmptyToNull(dto.RegistrationInfo);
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

    public async Task<IReadOnlyList<BookingRecordDto>> GetBookingsAsync(CancellationToken cancellationToken)
    {
        var bookings = await context.Bookings.AsNoTracking()
            .Include(booking => booking.Passenger)
            .Include(booking => booking.Trip).ThenInclude(trip => trip.Route)
            .Include(booking => booking.Trip).ThenInclude(trip => trip.Bus)
            .Include(booking => booking.BookingSeats).ThenInclude(seat => seat.TripSeat)
            .Include(booking => booking.Payments)
            .OrderByDescending(booking => booking.BookedAt).ToListAsync(cancellationToken);
        return bookings.Select(ToBookingDto).ToList();
    }

    public async Task<IReadOnlySet<int>> GetBookedSeatsAsync(
        string tripCode,
        string? excludeBookingCode,
        CancellationToken cancellationToken)
    {
        if (!long.TryParse(tripCode, out var tripId)) return new HashSet<int>();
        var query = context.BookingSeats.AsNoTracking().Where(seat =>
            seat.TripSeat.TripId == tripId &&
            (seat.BookingSeatStatus == "Reserved" || seat.BookingSeatStatus == "Confirmed"));
        if (!string.IsNullOrWhiteSpace(excludeBookingCode))
            query = query.Where(seat => seat.Booking.BookingReference != excludeBookingCode);
        var values = await query.Select(seat => seat.TripSeat.SeatNumber).ToListAsync(cancellationToken);
        return values.Where(value => int.TryParse(value, out _)).Select(int.Parse).ToHashSet();
    }

    public async Task<ServiceResult<BookingRecordDto>> CreateBookingAsync(BookingRecordDto dto, CancellationToken cancellationToken)
    {
        if (!TryNormalizeBookingStatus(dto.BookingStatus, out var requestedBookingStatus))
            return Failure<BookingRecordDto>(StatusCodes.Status400BadRequest, "Booking status is not supported by the database schema.");
        if (requestedBookingStatus != "Pending" ||
            dto.PaymentStatus.Equals("Paid", StringComparison.OrdinalIgnoreCase) ||
            dto.AmountPaid > 0)
            return Failure<BookingRecordDto>(StatusCodes.Status400BadRequest, "Create the booking as pending, then record its payment separately.");
        if (dto.FarePerSeat <= 0)
            return Failure<BookingRecordDto>(StatusCodes.Status400BadRequest, "Fare per seat must be greater than zero.");
        var settings = await context.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(item => item.SettingId == SystemSettingsService.PrimarySettingId, cancellationToken);
        if (settings is { MaintenanceMode: true })
            return Failure<BookingRecordDto>(StatusCodes.Status409Conflict, "New bookings are paused while maintenance mode is active.");
        var trip = await ResolveTripAsync(dto.RouteCode, dto.TravelDate, dto.DepartureTime, dto.BusPlateNumber, cancellationToken);
        if (trip is null) return Failure<BookingRecordDto>(StatusCodes.Status400BadRequest, "The selected trip does not exist.");
        var passenger = await context.Users.FirstOrDefaultAsync(user => user.Email == dto.PassengerEmail.Trim(), cancellationToken);
        if (passenger is null) return Failure<BookingRecordDto>(StatusCodes.Status400BadRequest, "Register the passenger by email before creating a booking.");
        var seatNumbers = dto.Seats.Distinct().ToArray();
        if (seatNumbers.Length == 0) return Failure<BookingRecordDto>(StatusCodes.Status400BadRequest, "Select at least one seat.");
        if (settings is not null && seatNumbers.Length > settings.MaxSeatsPerBooking)
            return Failure<BookingRecordDto>(StatusCodes.Status400BadRequest, $"A single booking cannot exceed {settings.MaxSeatsPerBooking} seat(s).");
        var seatStrings = seatNumbers.Select(number => number.ToString(CultureInfo.InvariantCulture)).ToArray();
        var tripSeats = await context.TripSeats.Include(seat => seat.BookingSeat).Where(seat =>
            seat.TripId == trip.TripId && seatStrings.Contains(seat.SeatNumber))
            .ToListAsync(cancellationToken);
        if (tripSeats.Count != seatNumbers.Length || tripSeats.Any(seat => seat.SeatStatus != "Available" || seat.BookingSeat != null))
            return Failure<BookingRecordDto>(StatusCodes.Status409Conflict, "One or more selected seats are no longer available.");

        var totalAmount = dto.FarePerSeat * seatNumbers.Length;
        var booking = new Booking
        {
            BookingReference = string.IsNullOrWhiteSpace(dto.BookingCode) ? CreateReference("BK") : dto.BookingCode.Trim(),
            PassengerId = passenger.UserId,
            TripId = trip.TripId,
            BookingStatus = "Pending",
            TotalAmount = totalAmount,
            BookedAt = DateTime.UtcNow
        };
        foreach (var tripSeat in tripSeats)
        {
            tripSeat.SeatStatus = "Held";
            booking.BookingSeats.Add(new BookingSeat
            {
                TripSeat = tripSeat,
                SeatPrice = dto.FarePerSeat,
                BookingSeatStatus = "Reserved",
                CreatedAt = DateTime.UtcNow
            });
        }
        context.Bookings.Add(booking);
        await context.SaveChangesAsync(cancellationToken);
        await LoadBookingAsync(booking, cancellationToken);
        return Success(ToBookingDto(booking), StatusCodes.Status201Created, "Booking created.");
    }

    public async Task<ServiceResult<BookingRecordDto>> UpdateBookingAsync(string code, BookingRecordDto dto, CancellationToken cancellationToken)
    {
        if (!TryNormalizeBookingStatus(dto.BookingStatus, out var requestedBookingStatus))
            return Failure<BookingRecordDto>(StatusCodes.Status400BadRequest, "Booking status is not supported by the database schema.");
        if (dto.FarePerSeat <= 0)
            return Failure<BookingRecordDto>(StatusCodes.Status400BadRequest, "Fare per seat must be greater than zero.");
        var booking = await FindBookingAsync(code, cancellationToken);
        if (booking is null) return Failure<BookingRecordDto>(StatusCodes.Status404NotFound, "Booking not found.");
        if (booking.Payments.Count != 0)
            return Failure<BookingRecordDto>(StatusCodes.Status409Conflict, "A booking with payments cannot be edited.");
        if (requestedBookingStatus != "Pending" ||
            dto.PaymentStatus.Equals("Paid", StringComparison.OrdinalIgnoreCase) ||
            dto.AmountPaid > 0)
            return Failure<BookingRecordDto>(StatusCodes.Status409Conflict, "A booking can only be confirmed by recording its full payment.");
        if (booking.BookingSeats.Any(seat => seat.Ticket is not null))
            return Failure<BookingRecordDto>(StatusCodes.Status409Conflict, "A booking with issued tickets cannot be edited.");
        var trip = await ResolveTripAsync(dto.RouteCode, dto.TravelDate, dto.DepartureTime, dto.BusPlateNumber, cancellationToken);
        var passenger = await context.Users.FirstOrDefaultAsync(user => user.Email == dto.PassengerEmail.Trim(), cancellationToken);
        if (trip is null || passenger is null)
            return Failure<BookingRecordDto>(StatusCodes.Status400BadRequest, "Select a valid trip and registered passenger.");
        var numbers = dto.Seats.Distinct().ToArray();
        if (numbers.Length == 0)
            return Failure<BookingRecordDto>(StatusCodes.Status400BadRequest, "Select at least one seat.");
        var seatStrings = numbers.Select(number => number.ToString(CultureInfo.InvariantCulture)).ToArray();
        var seats = await context.TripSeats.Include(seat => seat.BookingSeat).Where(seat =>
            seat.TripId == trip.TripId && seatStrings.Contains(seat.SeatNumber)).ToListAsync(cancellationToken);
        var currentSeatIds = booking.BookingSeats.Select(seat => seat.TripSeatId).ToHashSet();
        if (seats.Count != numbers.Length || seats.Any(seat =>
                (seat.SeatStatus != "Available" || seat.BookingSeat != null) && !currentSeatIds.Contains(seat.TripSeatId)))
            return Failure<BookingRecordDto>(StatusCodes.Status409Conflict, "One or more selected seats are no longer available.");

        foreach (var currentSeat in booking.BookingSeats)
        {
            currentSeat.TripSeat.SeatStatus = "Available";
        }
        context.BookingSeats.RemoveRange(booking.BookingSeats);
        booking.BookingSeats.Clear();
        booking.PassengerId = passenger.UserId;
        booking.TripId = trip.TripId;
        booking.BookingStatus = requestedBookingStatus;
        booking.TotalAmount = dto.FarePerSeat * numbers.Length;
        booking.UpdatedAt = DateTime.UtcNow;
        foreach (var tripSeat in seats)
        {
            tripSeat.SeatStatus = requestedBookingStatus == "Confirmed" ? "Booked" : "Held";
            booking.BookingSeats.Add(new BookingSeat
            {
                TripSeat = tripSeat,
                SeatPrice = dto.FarePerSeat,
                BookingSeatStatus = requestedBookingStatus == "Confirmed" ? "Confirmed" : "Reserved",
                CreatedAt = DateTime.UtcNow
            });
        }
        await context.SaveChangesAsync(cancellationToken);
        await LoadBookingAsync(booking, cancellationToken);
        return Success(ToBookingDto(booking), StatusCodes.Status200OK, "Booking updated.");
    }

    public async Task<ServiceResult<BookingRecordDto>> CancelBookingAsync(string code, CancellationToken cancellationToken)
    {
        var booking = await FindBookingAsync(code, cancellationToken);
        if (booking is null) return Failure<BookingRecordDto>(StatusCodes.Status404NotFound, "Booking not found.");
        if (booking.BookingSeats.Any(seat => seat.Ticket?.TicketStatus == "Used"))
            return Failure<BookingRecordDto>(StatusCodes.Status409Conflict, "A booking with used tickets cannot be cancelled.");
        booking.BookingStatus = "Cancelled";
        booking.UpdatedAt = DateTime.UtcNow;
        foreach (var seat in booking.BookingSeats)
        {
            seat.BookingSeatStatus = "Cancelled";
            if (seat.Ticket is not null) seat.Ticket.TicketStatus = "Cancelled";
            if (seat.Ticket is null) seat.TripSeat.SeatStatus = "Available";
        }
        foreach (var payment in booking.Payments.Where(payment => payment.PaymentStatus == "Successful"))
            payment.PaymentStatus = "Refunded";
        await context.SaveChangesAsync(cancellationToken);
        return Success(ToBookingDto(booking), StatusCodes.Status200OK, "Booking cancelled.");
    }

    public async Task<ServiceResult<object?>> DeleteBookingAsync(string code, CancellationToken cancellationToken)
    {
        var booking = await FindBookingAsync(code, cancellationToken);
        if (booking is null) return Failure<object?>(StatusCodes.Status404NotFound, "Booking not found.");
        if (booking.Payments.Count != 0 || booking.BookingSeats.Any(seat => seat.Ticket is not null))
            return Failure<object?>(StatusCodes.Status409Conflict, "A booking with payments or tickets cannot be deleted.");
        foreach (var seat in booking.BookingSeats) seat.TripSeat.SeatStatus = "Available";
        context.BookingSeats.RemoveRange(booking.BookingSeats);
        context.Bookings.Remove(booking);
        await context.SaveChangesAsync(cancellationToken);
        return Success<object?>(null, StatusCodes.Status204NoContent, "Booking deleted.");
    }

    public async Task<IReadOnlyList<TicketRecordDto>> GetTicketsAsync(
        Guid? issuedByUserId,
        CancellationToken cancellationToken)
    {
        var query = context.Tickets.AsNoTracking();
        if (issuedByUserId.HasValue)
            query = query.Where(ticket => ticket.IssuedByUserId == issuedByUserId);
        var tickets = await query
            .Include(ticket => ticket.IssuedByUser)
            .Include(ticket => ticket.TicketScan).ThenInclude(scan => scan!.ScannedByNavigation)
            .Include(ticket => ticket.BookingSeat).ThenInclude(seat => seat.Booking).ThenInclude(booking => booking.Passenger)
            .Include(ticket => ticket.BookingSeat).ThenInclude(seat => seat.Booking).ThenInclude(booking => booking.Payments)
            .Include(ticket => ticket.BookingSeat).ThenInclude(seat => seat.Booking).ThenInclude(booking => booking.Trip).ThenInclude(trip => trip.Route)
            .Include(ticket => ticket.BookingSeat).ThenInclude(seat => seat.Booking).ThenInclude(booking => booking.Trip).ThenInclude(trip => trip.Bus)
            .Include(ticket => ticket.BookingSeat).ThenInclude(seat => seat.TripSeat)
            .OrderByDescending(ticket => ticket.IssuedAt).ToListAsync(cancellationToken);
        return tickets.Select(ToTicketDto).ToList();
    }

    public async Task<ServiceResult<TicketRecordDto>> CreateTicketAsync(
        TicketRecordDto dto,
        Guid? issuedByUserId,
        CancellationToken cancellationToken)
    {
        if (!TryNormalizeTicketStatus(dto.Status, out var ticketStatus))
            return Failure<TicketRecordDto>(StatusCodes.Status400BadRequest, "Ticket status is not supported by the database schema.");
        var booking = await FindBookingAsync(dto.BookingCode, cancellationToken);
        if (booking is null) return Failure<TicketRecordDto>(StatusCodes.Status404NotFound, "The referenced booking does not exist.");
        if (booking.BookingStatus == "Cancelled") return Failure<TicketRecordDto>(StatusCodes.Status409Conflict, "Tickets cannot be issued for a cancelled booking.");
        if (booking.Payments.Where(payment => payment.PaymentStatus == "Successful").Sum(payment => payment.Amount) < booking.TotalAmount)
            return Failure<TicketRecordDto>(StatusCodes.Status409Conflict, "Payment must be completed before a ticket can be issued.");
        var seat = booking.BookingSeats.FirstOrDefault(item =>
            item.TripSeat.SeatNumber == dto.SeatNumber.ToString(CultureInfo.InvariantCulture));
        if (seat is null) return Failure<TicketRecordDto>(StatusCodes.Status400BadRequest, "The seat is not reserved by this booking.");
        if (seat.Ticket is not null) return Failure<TicketRecordDto>(StatusCodes.Status409Conflict, "A ticket already exists for that seat.");
        var ticket = new Ticket
        {
            BookingSeatId = seat.BookingSeatId,
            TicketNumber = string.IsNullOrWhiteSpace(dto.TicketCode) ? CreateReference("TK") : dto.TicketCode.Trim(),
            TicketStatus = ticketStatus,
            IssuedAt = DateTime.UtcNow,
            IssuedByUserId = issuedByUserId
        };
        context.Tickets.Add(ticket);
        await context.SaveChangesAsync(cancellationToken);
        await LoadTicketAsync(ticket, cancellationToken);
        return Success(ToTicketDto(ticket), StatusCodes.Status201Created, "Ticket issued.");
    }

    public async Task<ServiceResult<TicketRecordDto>> UpdateTicketAsync(
        string code,
        TicketRecordDto dto,
        Guid? officerUserId,
        CancellationToken cancellationToken)
    {
        var ticket = await FindTicketAsync(code, cancellationToken);
        if (ticket is null) return Failure<TicketRecordDto>(StatusCodes.Status404NotFound, "Ticket not found.");
        if (officerUserId.HasValue && ticket.IssuedByUserId != officerUserId)
            return Failure<TicketRecordDto>(StatusCodes.Status404NotFound, "Ticket not found.");
        if (!TryNormalizeTicketStatus(dto.Status, out var status))
            return Failure<TicketRecordDto>(StatusCodes.Status400BadRequest, "Ticket status is not supported by the database schema.");
        if (ticket.TicketStatus == "Used" && status != "Used")
            return Failure<TicketRecordDto>(StatusCodes.Status409Conflict, "A used ticket cannot be changed back to another status.");
        ticket.TicketStatus = status;
        ticket.UsedAt = status == "Used" ? ticket.UsedAt ?? DateTime.UtcNow : null;
        await context.SaveChangesAsync(cancellationToken);
        await LoadTicketAsync(ticket, cancellationToken);
        return Success(ToTicketDto(ticket), StatusCodes.Status200OK, "Ticket updated.");
    }

    public async Task<ServiceResult<TicketRecordDto>> VerifyTicketAsync(
        VerifyTicketRequest request,
        string? scannedBy,
        CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(scannedBy, out var scannerId))
            return Failure<TicketRecordDto>(StatusCodes.Status401Unauthorized, "The authenticated scanner identifier is invalid.");
        var identifier = request.Identifier.Trim();
        var ticket = await FindTicketAsync(identifier, cancellationToken);
        if (ticket is null) return Failure<TicketRecordDto>(StatusCodes.Status404NotFound, "No ticket matched that identifier.");
        if (ticket.TicketStatus == "Cancelled") return Failure<TicketRecordDto>(StatusCodes.Status409Conflict, "This ticket has been cancelled.");
        if (ticket.TicketStatus == "Used") return Failure<TicketRecordDto>(StatusCodes.Status409Conflict, "This ticket has already been used.");
        ticket.TicketStatus = "Used";
        ticket.UsedAt = DateTime.UtcNow;
        context.TicketScans.Add(new TicketScan
        {
            Ticket = ticket,
            ScannedBy = scannerId,
            ScanResult = "Valid",
            ScannedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync(cancellationToken);
        await LoadTicketAsync(ticket, cancellationToken);
        return Success(ToTicketDto(ticket), StatusCodes.Status200OK, "Boarding confirmed.");
    }

    public async Task<ServiceResult<TicketRecordDto>> CancelTicketAsync(
        string code,
        Guid? officerUserId,
        CancellationToken cancellationToken)
    {
        var ticket = await FindTicketAsync(code, cancellationToken);
        if (ticket is null) return Failure<TicketRecordDto>(StatusCodes.Status404NotFound, "Ticket not found.");
        if (officerUserId.HasValue && ticket.IssuedByUserId != officerUserId)
            return Failure<TicketRecordDto>(StatusCodes.Status404NotFound, "Ticket not found.");
        if (ticket.TicketStatus == "Used") return Failure<TicketRecordDto>(StatusCodes.Status409Conflict, "A used ticket cannot be cancelled.");
        if (officerUserId.HasValue)
        {
            var settings = await context.SystemSettings.AsNoTracking()
                .FirstOrDefaultAsync(item => item.SettingId == SystemSettingsService.PrimarySettingId, cancellationToken);
            if (settings is { AllowTicketCancellation: false })
                return Failure<TicketRecordDto>(StatusCodes.Status403Forbidden, "Ticket cancellation is currently disabled by system settings.");
            if (settings is { CancellationNoticeHours: > 0 })
            {
                var departure = ticket.BookingSeat.Booking.Trip.DepartureTime;
                if (departure - DateTime.Now < TimeSpan.FromHours(settings.CancellationNoticeHours))
                    return Failure<TicketRecordDto>(
                        StatusCodes.Status409Conflict,
                        $"Tickets must be cancelled at least {settings.CancellationNoticeHours} hour(s) before departure.");
            }
        }
        ticket.TicketStatus = "Cancelled";
        await context.SaveChangesAsync(cancellationToken);
        await LoadTicketAsync(ticket, cancellationToken);
        return Success(ToTicketDto(ticket), StatusCodes.Status200OK, "Ticket cancelled.");
    }

    public async Task<ServiceResult<object?>> DeleteTicketAsync(string code, CancellationToken cancellationToken)
    {
        var ticket = await FindTicketAsync(code, cancellationToken);
        if (ticket is null) return Failure<object?>(StatusCodes.Status404NotFound, "Ticket not found.");
        if (ticket.TicketScan is not null) return Failure<object?>(StatusCodes.Status409Conflict, "A scanned ticket cannot be deleted.");
        context.Tickets.Remove(ticket);
        await context.SaveChangesAsync(cancellationToken);
        return Success<object?>(null, StatusCodes.Status204NoContent, "Ticket deleted.");
    }

    public async Task<IReadOnlyList<PaymentRecordDto>> GetPaymentsAsync(
        Guid? recordedByUserId,
        CancellationToken cancellationToken)
    {
        var query = context.Payments.AsNoTracking();
        if (recordedByUserId.HasValue)
            query = query.Where(payment => payment.RecordedByUserId == recordedByUserId);
        var payments = await query
            .Include(payment => payment.Booking).ThenInclude(booking => booking.Passenger)
            .Include(payment => payment.Booking).ThenInclude(booking => booking.Trip).ThenInclude(trip => trip.Route)
            .Include(payment => payment.Booking).ThenInclude(booking => booking.BookingSeats).ThenInclude(seat => seat.Ticket)
            .Include(payment => payment.RecordedByUser)
            .OrderByDescending(payment => payment.CreatedAt).ToListAsync(cancellationToken);
        return payments.Select(ToPaymentDto).ToList();
    }

    public async Task<ServiceResult<PaymentRecordDto>> CreatePaymentAsync(
        PaymentRecordDto dto,
        Guid? recordedByUserId,
        CancellationToken cancellationToken)
    {
        if (!TryNormalizePaymentStatus(dto.PaymentStatus, out var paymentStatus))
            return Failure<PaymentRecordDto>(StatusCodes.Status400BadRequest, "Payment status is not supported by the database schema.");
        var booking = await FindBookingAsync(dto.BookingCode, cancellationToken);
        if (booking is null) return Failure<PaymentRecordDto>(StatusCodes.Status404NotFound, "The referenced booking does not exist.");
        if (dto.Amount <= 0) return Failure<PaymentRecordDto>(StatusCodes.Status400BadRequest, "Payment amount must be greater than zero.");
        if (booking.BookingStatus == "Cancelled") return Failure<PaymentRecordDto>(StatusCodes.Status409Conflict, "Payments cannot be recorded for a cancelled booking.");
        if (string.IsNullOrWhiteSpace(dto.PaymentMethod) ||
            !new[] { "Cash", "Telebirr", "CBE Birr", "Chapa", "Card" }.Contains(dto.PaymentMethod.Trim(), StringComparer.OrdinalIgnoreCase))
            return Failure<PaymentRecordDto>(StatusCodes.Status400BadRequest, "Select a supported payment method.");
        var settings = await context.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(item => item.SettingId == SystemSettingsService.PrimarySettingId, cancellationToken);
        if (settings is not null)
        {
            bool methodEnabled = dto.PaymentMethod.Trim().ToLowerInvariant() switch
            {
                "cash" => settings.EnableCashPayments,
                "telebirr" => settings.EnableTelebirr,
                "cbe birr" => settings.EnableCbeBirr,
                "chapa" => settings.EnableChapa,
                "card" => settings.EnableCardPayments,
                _ => false
            };
            if (!methodEnabled)
                return Failure<PaymentRecordDto>(StatusCodes.Status400BadRequest, $"{dto.PaymentMethod.Trim()} payments are currently disabled in system settings.");
        }
        if (paymentStatus is not ("Successful" or "Pending" or "Failed"))
            return Failure<PaymentRecordDto>(StatusCodes.Status400BadRequest, "Use the refund operation to refund a payment.");
        if (paymentStatus == "Successful")
        {
            var paidSoFar = booking.Payments
                .Where(item => item.PaymentStatus == "Successful")
                .Sum(item => item.Amount);
            if (dto.Amount > booking.TotalAmount - paidSoFar)
                return Failure<PaymentRecordDto>(StatusCodes.Status400BadRequest, "Payment amount cannot exceed the booking balance.");
        }
        var status = paymentStatus;
        var payment = new Payment
        {
            BookingId = booking.BookingId,
            PaymentProvider = string.IsNullOrWhiteSpace(dto.PaymentMethod) ? "Cash" : dto.PaymentMethod.Trim(),
            TransactionReference = string.IsNullOrWhiteSpace(dto.ReceiptNumber) ? CreateReference("REC") : dto.ReceiptNumber.Trim(),
            Amount = dto.Amount,
            Currency = "ETB",
            PaymentStatus = status,
            PaidAt = status == "Successful" ? DateTime.UtcNow : null,
            CreatedAt = DateTime.UtcNow,
            RecordedByUserId = recordedByUserId
        };
        context.Payments.Add(payment);
        if (status == "Successful")
        {
            var successfulTotal = booking.Payments
                .Where(item => item.PaymentStatus == "Successful")
                .Sum(item => item.Amount) + payment.Amount;
            if (successfulTotal >= booking.TotalAmount)
            {
                booking.BookingStatus = "Confirmed";
                foreach (var seat in booking.BookingSeats)
                {
                    seat.BookingSeatStatus = "Confirmed";
                    seat.TripSeat.SeatStatus = "Booked";
                }
            }
        }
        await context.SaveChangesAsync(cancellationToken);
        await LoadPaymentAsync(payment, cancellationToken);
        return Success(ToPaymentDto(payment), StatusCodes.Status201Created, "Payment recorded.");
    }

    public async Task<ServiceResult<PaymentRecordDto>> RefundPaymentAsync(
        string receiptNumber,
        string notes,
        Guid? officerUserId,
        CancellationToken cancellationToken)
    {
        var payment = await context.Payments.Include(item => item.RecordedByUser).Include(item => item.Booking)
            .ThenInclude(booking => booking.BookingSeats).ThenInclude(seat => seat.TripSeat)
            .Include(item => item.Booking).ThenInclude(booking => booking.BookingSeats).ThenInclude(seat => seat.Ticket)
            .FirstOrDefaultAsync(item => item.TransactionReference == receiptNumber || item.PaymentId.ToString() == receiptNumber, cancellationToken);
        if (payment is null) return Failure<PaymentRecordDto>(StatusCodes.Status404NotFound, "Payment receipt not found.");
        if (officerUserId.HasValue && payment.RecordedByUserId != officerUserId)
            return Failure<PaymentRecordDto>(StatusCodes.Status404NotFound, "Payment receipt not found.");
        if (payment.PaymentStatus == "Refunded") return Failure<PaymentRecordDto>(StatusCodes.Status409Conflict, "This payment has already been refunded.");
        if (payment.PaymentStatus != "Successful")
            return Failure<PaymentRecordDto>(StatusCodes.Status409Conflict, "Only a successful payment can be refunded.");
        if (officerUserId.HasValue)
        {
            var settings = await context.SystemSettings.AsNoTracking()
                .FirstOrDefaultAsync(item => item.SettingId == SystemSettingsService.PrimarySettingId, cancellationToken);
            if (settings is { AllowRefunds: false })
                return Failure<PaymentRecordDto>(StatusCodes.Status403Forbidden, "Refund processing is currently disabled by system settings.");
        }
        if (await context.Tickets.AnyAsync(ticket =>
                ticket.BookingSeat.BookingId == payment.BookingId && ticket.TicketStatus == "Used", cancellationToken))
            return Failure<PaymentRecordDto>(StatusCodes.Status409Conflict, "A booking with used tickets cannot be refunded.");
        payment.PaymentStatus = "Refunded";
        payment.Booking.BookingStatus = "Cancelled";
        foreach (var seat in payment.Booking.BookingSeats)
        {
            seat.BookingSeatStatus = "Cancelled";
            if (seat.Ticket is null) seat.TripSeat.SeatStatus = "Available";
            else seat.Ticket.TicketStatus = "Cancelled";
        }
        await context.SaveChangesAsync(cancellationToken);
        await LoadPaymentAsync(payment, cancellationToken);
        return Success(ToPaymentDto(payment), StatusCodes.Status200OK, "Payment refunded.");
    }

    public async Task<IReadOnlyList<CustomerInquiryDto>> GetInquiriesAsync(CancellationToken cancellationToken) =>
        (await context.CustomerInquiries.AsNoTracking().OrderByDescending(item => item.RecordedAt).ToListAsync(cancellationToken))
        .Select(ToInquiryDto).ToList();

    public async Task<ServiceResult<CustomerInquiryDto>> CreateInquiryAsync(CustomerInquiryDto dto, CancellationToken cancellationToken)
    {
        var inquiry = new CustomerInquiryEntity
        {
            InquiryCode = string.IsNullOrWhiteSpace(dto.InquiryCode) ? CreateReference("INQ") : dto.InquiryCode.Trim(),
            PassengerName = dto.PassengerName.Trim(),
            ContactPhone = dto.ContactPhone.Trim(),
            Category = dto.Category.Trim(),
            Subject = dto.Subject.Trim(),
            Details = dto.Details.Trim(),
            Status = "Open",
            RecordedAt = DateTime.UtcNow
        };
        context.CustomerInquiries.Add(inquiry);
        await context.SaveChangesAsync(cancellationToken);
        return Success(ToInquiryDto(inquiry), StatusCodes.Status201Created, "Inquiry recorded.");
    }

    public async Task<ServiceResult<CustomerInquiryDto>> ResolveInquiryAsync(
        string code,
        string resolution,
        CancellationToken cancellationToken)
    {
        var inquiry = await context.CustomerInquiries.FirstOrDefaultAsync(item => item.InquiryCode == code, cancellationToken);
        if (inquiry is null) return Failure<CustomerInquiryDto>(StatusCodes.Status404NotFound, "Inquiry not found.");
        inquiry.Status = "Resolved";
        inquiry.ResolutionNotes = resolution.Trim();
        await context.SaveChangesAsync(cancellationToken);
        return Success(ToInquiryDto(inquiry), StatusCodes.Status200OK, "Inquiry resolved.");
    }

    private async Task<Bus?> FindBusAsync(string code, CancellationToken cancellationToken) =>
        long.TryParse(code, out var id)
            ? await context.Buses.Include(bus => bus.Driver).ThenInclude(driver => driver!.User)
                .FirstOrDefaultAsync(bus => bus.BusId == id, cancellationToken)
            : await context.Buses.Include(bus => bus.Driver).ThenInclude(driver => driver!.User)
                .FirstOrDefaultAsync(bus => bus.PlateNumber == code, cancellationToken);

    private async Task<SchemaRoute?> FindRouteAsync(string code, CancellationToken cancellationToken) =>
        long.TryParse(code, out var id)
            ? await context.Routes.FirstOrDefaultAsync(route => route.RouteId == id, cancellationToken)
            : null;

    private async Task<Trip?> FindTripAsync(string code, CancellationToken cancellationToken) =>
        long.TryParse(code, out var id)
            ? await context.Trips.Include(trip => trip.Route).Include(trip => trip.Bus)
                .Include(trip => trip.Driver).ThenInclude(driver => driver.User)
                .Include(trip => trip.DriverAssignment).Include(trip => trip.TripSeats)
                .FirstOrDefaultAsync(trip => trip.TripId == id, cancellationToken)
            : null;

    private async Task<Booking?> FindBookingAsync(string code, CancellationToken cancellationToken) =>
        await context.Bookings.Include(booking => booking.Passenger)
            .Include(booking => booking.Trip).ThenInclude(trip => trip.Route)
            .Include(booking => booking.Trip).ThenInclude(trip => trip.Bus)
            .Include(booking => booking.BookingSeats).ThenInclude(seat => seat.TripSeat)
            .Include(booking => booking.BookingSeats).ThenInclude(seat => seat.Ticket)
            .Include(booking => booking.Payments)
            .FirstOrDefaultAsync(booking => booking.BookingReference == code, cancellationToken);

    private async Task<Ticket?> FindTicketAsync(string code, CancellationToken cancellationToken) =>
        await context.Tickets
            .Include(ticket => ticket.IssuedByUser)
            .Include(ticket => ticket.TicketScan).ThenInclude(scan => scan!.ScannedByNavigation)
            .Include(ticket => ticket.BookingSeat).ThenInclude(seat => seat.Booking).ThenInclude(booking => booking.Passenger)
            .Include(ticket => ticket.BookingSeat).ThenInclude(seat => seat.Booking).ThenInclude(booking => booking.Payments)
            .Include(ticket => ticket.BookingSeat).ThenInclude(seat => seat.Booking).ThenInclude(booking => booking.Trip).ThenInclude(trip => trip.Route)
            .Include(ticket => ticket.BookingSeat).ThenInclude(seat => seat.Booking).ThenInclude(booking => booking.Trip).ThenInclude(trip => trip.Bus)
            .Include(ticket => ticket.BookingSeat).ThenInclude(seat => seat.TripSeat)
            .FirstOrDefaultAsync(ticket =>
                ticket.TicketNumber == code ||
                ticket.QrCodeToken.ToString() == code ||
                ticket.BookingSeat.Booking.BookingReference == code,
                cancellationToken);

    private async Task<Driver?> FindDriverAsync(string? identifier, string? name, CancellationToken cancellationToken)
    {
        var value = string.IsNullOrWhiteSpace(identifier) ? name?.Trim() : identifier.Trim();
        if (string.IsNullOrWhiteSpace(value)) return null;
        var query = context.Drivers.Include(driver => driver.User)
            .Where(driver => driver.DriverStatus == "Active" && driver.User.AccountStatus == "Active");
        if (Guid.TryParse(value, out var id))
            return await query.FirstOrDefaultAsync(driver => driver.DriverId == id || driver.UserId == id, cancellationToken);
        return await query.FirstOrDefaultAsync(driver =>
            driver.User.Email == value ||
            driver.User.Username == value ||
            driver.User.FullName == value,
            cancellationToken);
    }

    private async Task<BusLevel?> ResolveBusLevelAsync(string? name, CancellationToken cancellationToken) =>
        await context.BusLevels.FirstOrDefaultAsync(
            level => level.LevelName == (string.IsNullOrWhiteSpace(name) ? "Standard" : name.Trim()),
            cancellationToken);

    private async Task<Trip?> ResolveTripAsync(
        string routeCode,
        DateTime travelDate,
        string departureTime,
        string busPlate,
        CancellationToken cancellationToken)
    {
        if (!long.TryParse(routeCode, out var routeId) ||
            !DateTime.TryParse($"{travelDate:yyyy-MM-dd} {departureTime}", CultureInfo.CurrentCulture, DateTimeStyles.None, out var departure))
            return null;
        return await context.Trips.Include(trip => trip.Route).Include(trip => trip.Bus)
            .Include(trip => trip.Driver).ThenInclude(driver => driver.User)
            .Include(trip => trip.TripSeats).ThenInclude(seat => seat.BookingSeat)
            .Include(trip => trip.Bookings).ThenInclude(booking => booking.Passenger)
            .Include(trip => trip.Bookings).ThenInclude(booking => booking.BookingSeats).ThenInclude(seat => seat.TripSeat)
            .FirstOrDefaultAsync(trip =>
                trip.RouteId == routeId && trip.Bus.PlateNumber == busPlate.Trim() &&
                trip.DepartureTime.Date == travelDate.Date &&
                trip.DepartureTime.Hour == departure.Hour && trip.DepartureTime.Minute == departure.Minute,
                cancellationToken);
    }

    private async Task LoadTripAsync(Trip trip, CancellationToken cancellationToken)
    {
        await context.Entry(trip).Reference(item => item.Route).LoadAsync(cancellationToken);
        await context.Entry(trip).Reference(item => item.Bus).LoadAsync(cancellationToken);
        await context.Entry(trip).Reference(item => item.Driver).Query().Include(item => item.User).LoadAsync(cancellationToken);
        await context.Entry(trip).Reference(item => item.DriverAssignment).LoadAsync(cancellationToken);
        await context.Entry(trip).Collection(item => item.TripSeats).LoadAsync(cancellationToken);
    }

    private async Task LoadBookingAsync(Booking booking, CancellationToken cancellationToken)
    {
        await context.Entry(booking).Reference(item => item.Passenger).LoadAsync(cancellationToken);
        await context.Entry(booking).Reference(item => item.Trip).Query()
            .Include(item => item.Route).Include(item => item.Bus).LoadAsync(cancellationToken);
        await context.Entry(booking).Collection(item => item.BookingSeats).Query()
            .Include(item => item.TripSeat).Include(item => item.Ticket).LoadAsync(cancellationToken);
        await context.Entry(booking).Collection(item => item.Payments).LoadAsync(cancellationToken);
    }

    private async Task LoadTicketAsync(Ticket ticket, CancellationToken cancellationToken)
    {
        await context.Entry(ticket).Reference(item => item.IssuedByUser).LoadAsync(cancellationToken);
        await context.Entry(ticket).Reference(item => item.BookingSeat).Query()
            .Include(item => item.TripSeat)
            .Include(item => item.Booking).ThenInclude(item => item.Passenger)
            .Include(item => item.Booking).ThenInclude(item => item.Payments)
            .Include(item => item.Booking).ThenInclude(item => item.Trip).ThenInclude(item => item.Route)
            .Include(item => item.Booking).ThenInclude(item => item.Trip).ThenInclude(item => item.Bus)
            .LoadAsync(cancellationToken);
        await context.Entry(ticket).Reference(item => item.TicketScan).Query()
            .Include(item => item!.ScannedByNavigation).LoadAsync(cancellationToken);
    }

    private async Task LoadPaymentAsync(Payment payment, CancellationToken cancellationToken)
    {
        await context.Entry(payment).Reference(item => item.Booking).Query()
            .Include(item => item.Passenger)
            .Include(item => item.Trip).ThenInclude(item => item.Route)
            .Include(item => item.BookingSeats).ThenInclude(seat => seat.Ticket)
            .LoadAsync(cancellationToken);
        await context.Entry(payment).Reference(item => item.RecordedByUser).LoadAsync(cancellationToken);
    }

    private static BusRecordDto ToBusDto(Bus bus) => new()
    {
        BusCode = bus.BusId.ToString(CultureInfo.InvariantCulture),
        PlateNumber = bus.PlateNumber,
        Manufacturer = bus.Manufacturer ?? string.Empty,
        Model = bus.BusModel ?? string.Empty,
        BusType = bus.BusLevel?.LevelName ?? bus.BusType ?? string.Empty,
        Capacity = bus.SeatCapacity,
        DriverEmail = bus.Driver?.User?.Email ?? string.Empty,
        RegistrationDate = bus.ManufacturerYear.HasValue ? new DateTime(bus.ManufacturerYear.Value, 1, 1) : default,
        RegistrationInfo = bus.LicenseNumber ?? string.Empty,
        Status = bus.Status == "Available" ? "Active" : bus.Status,
        AssignedTrip = bus.Trips?.FirstOrDefault()?.TripId.ToString(CultureInfo.InvariantCulture) ?? "None / Available"
    };

    private static RouteRecordDto ToRouteDto(SchemaRoute route) => new()
    {
        RouteCode = route.RouteId.ToString(CultureInfo.InvariantCulture),
        RouteName = route.RouteName,
        Source = route.Origin,
        Destination = route.Destination,
        DistanceKm = route.DistanceKm.HasValue ? (int)route.DistanceKm.Value : 0,
        EstimatedTime = route.EstimatedDurationMinutes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
        BaseFare = route.DriverAssignments?.Select(item => item.PricePerSeat).DefaultIfEmpty(0).Min() ?? 0,
        Status = "Active",
        Description = route.Description ?? string.Empty,
        CreatedAt = route.CreatedAt
    };

    private static TripRecordDto ToTripDto(Trip trip) => new()
    {
        TripCode = trip.TripId.ToString(CultureInfo.InvariantCulture),
        RouteCode = trip.RouteId.ToString(CultureInfo.InvariantCulture),
        RouteName = trip.Route.RouteName,
        Source = trip.Route.Origin,
        Destination = trip.Route.Destination,
        BusPlateNumber = trip.Bus.PlateNumber,
        DriverName = trip.Driver.User.FullName,
        DriverUsername = trip.Driver.User.Username,
        DepartureDate = trip.DepartureTime.Date,
        DepartureTime = trip.DepartureTime.ToString("HH:mm"),
        EstimatedArrival = trip.ExpectedArrival.ToString("HH:mm"),
        TotalSeats = trip.TripSeats.Count,
        BookedSeats = trip.TripSeats.Count(seat => seat.SeatStatus == "Booked" || seat.SeatStatus == "Held"),
        Fare = trip.DriverAssignment?.PricePerSeat ?? 0,
        Status = trip.TripStatus
    };

    private static BookingRecordDto ToBookingDto(Booking booking)
    {
        var successfulPayments = booking.Payments.Where(payment => payment.PaymentStatus == "Successful").ToList();
        var amountPaid = successfulPayments.Sum(payment => payment.Amount);
        var firstSeat = booking.BookingSeats.FirstOrDefault();
        return new BookingRecordDto
        {
            BookingCode = booking.BookingReference,
            PassengerName = booking.Passenger.FullName,
            PassengerPhone = booking.Passenger.PhoneNumber,
            PassengerEmail = booking.Passenger.Email,
            RouteCode = booking.Trip.RouteId.ToString(CultureInfo.InvariantCulture),
            RouteName = booking.Trip.Route.RouteName,
            Source = booking.Trip.Route.Origin,
            Destination = booking.Trip.Route.Destination,
            TravelDate = booking.Trip.DepartureTime.Date,
            DepartureTime = booking.Trip.DepartureTime.ToString("HH:mm"),
            BusPlateNumber = booking.Trip.Bus.PlateNumber,
            Seats = booking.BookingSeats.Select(seat => int.TryParse(seat.TripSeat.SeatNumber, out var number) ? number : 0)
                .Where(number => number > 0).ToList(),
            FarePerSeat = firstSeat?.SeatPrice ?? 0,
            TotalAmount = booking.TotalAmount,
            AmountPaid = amountPaid,
            BookingStatus = booking.BookingStatus,
            PaymentStatus = amountPaid >= booking.TotalAmount && booking.TotalAmount > 0 ? "Paid" : amountPaid > 0 ? "Partial" : "Unpaid",
            BookingDate = booking.BookedAt
        };
    }

    private static TicketRecordDto ToTicketDto(Ticket ticket)
    {
        var booking = ticket.BookingSeat.Booking;
        var trip = booking.Trip;
        string paymentStatus = booking.Payments.Any(payment => payment.PaymentStatus == "Successful")
            ? "Paid"
            : booking.Payments.Any(payment => payment.PaymentStatus == "Refunded")
                ? "Refunded"
                : "Pending";

        return new TicketRecordDto
        {
            TicketCode = ticket.TicketNumber,
            BookingCode = booking.BookingReference,
            PassengerName = booking.Passenger.FullName,
            PassengerPhone = booking.Passenger.PhoneNumber,
            PassengerEmail = booking.Passenger.Email,
            RouteCode = trip.RouteId.ToString(CultureInfo.InvariantCulture),
            RouteName = trip.Route.RouteName,
            Source = trip.Route.Origin,
            Destination = trip.Route.Destination,
            TravelDate = trip.DepartureTime.Date,
            DepartureTime = trip.DepartureTime.ToString("HH:mm"),
            GateNumber = string.Empty,
            BusPlateNumber = trip.Bus.PlateNumber,
            BusModel = trip.Bus.BusModel ?? string.Empty,
            SeatNumber = int.TryParse(ticket.BookingSeat.TripSeat.SeatNumber, out var number) ? number : 0,
            FareAmount = ticket.BookingSeat.SeatPrice,
            Status = ticket.TicketStatus switch
            {
                "Used" => "Boarded",
                "Issued" => "Valid",
                _ => ticket.TicketStatus
            },
            SecurityVerificationCode = ticket.QrCodeToken.ToString(),
            IssuedDate = DateTime.SpecifyKind(ticket.IssuedAt, DateTimeKind.Utc),
            BoardedTime = ticket.UsedAt.HasValue ? DateTime.SpecifyKind(ticket.UsedAt.Value, DateTimeKind.Utc) : null,
            VerifiedBy = ticket.TicketScan?.ScannedByNavigation.FullName ?? string.Empty,
            PaymentStatus = paymentStatus,
            IssuedByOfficer = ticket.IssuedByUser?.FullName ?? string.Empty
        };
    }

    public async Task<OperationalPoliciesDto> GetOperationalPoliciesAsync(CancellationToken cancellationToken)
    {
        var settings = await context.SystemSettings.AsNoTracking()
            .FirstOrDefaultAsync(item => item.SettingId == SystemSettingsService.PrimarySettingId, cancellationToken)
            ?? SystemSettingsService.CreateDefaultSetting();

        return new OperationalPoliciesDto(
            settings.AllowTicketCancellation,
            settings.CancellationNoticeHours,
            settings.RefundFeePercent,
            settings.SeatHoldMinutes,
            settings.MaxSeatsPerBooking,
            settings.EnableCashPayments,
            settings.EnableTelebirr,
            settings.EnableCbeBirr,
            settings.EnableChapa,
            settings.EnableCardPayments,
            settings.Currency,
            settings.AllowRefunds,
            settings.MaintenanceMode);
    }

    private static PaymentRecordDto ToPaymentDto(Payment payment)
    {
        var ticketNumbers = payment.Booking.BookingSeats
            .Select(seat => seat.Ticket?.TicketNumber)
            .Where(number => !string.IsNullOrWhiteSpace(number))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        return new PaymentRecordDto
        {
            ReceiptNumber = payment.TransactionReference ?? payment.PaymentId.ToString(CultureInfo.InvariantCulture),
            BookingCode = payment.Booking.BookingReference,
            TicketCode = string.Join(", ", ticketNumbers),
            PassengerName = payment.Booking.Passenger.FullName,
            RouteName = payment.Booking.Trip.Route.RouteName,
            Amount = payment.Amount,
            PaymentMethod = payment.PaymentProvider,
            PaymentStatus = payment.PaymentStatus,
            TransactionDate = DateTime.SpecifyKind(payment.PaidAt ?? payment.CreatedAt, DateTimeKind.Utc),
            CashierName = payment.RecordedByUser?.FullName ?? string.Empty
        };
    }

    private static CustomerInquiryDto ToInquiryDto(CustomerInquiryEntity inquiry) => new()
    {
        InquiryCode = inquiry.InquiryCode,
        PassengerName = inquiry.PassengerName,
        ContactPhone = inquiry.ContactPhone,
        Category = inquiry.Category,
        Subject = inquiry.Subject,
        Details = inquiry.Details,
        Status = inquiry.Status,
        RecordedDate = inquiry.RecordedAt,
        AttendedBy = inquiry.AttendedBy ?? string.Empty,
        ResolutionNotes = inquiry.ResolutionNotes ?? string.Empty
    };

    private static bool TryNormalizeBusStatus(string status, out string normalized)
    {
        normalized = status.Trim().ToLowerInvariant() switch
        {
            "active" or "available" => "Available",
            "inactive" => "Inactive",
            "maintenance" => "Maintenance",
            _ => string.Empty
        };
        return normalized.Length > 0;
    }

    private static bool TryNormalizeTripStatus(string status, out string normalized)
    {
        normalized = status.Trim().ToLowerInvariant() switch
        {
            "on route" or "departed" or "started" => "Started",
            "scheduled" => "Scheduled",
            "boarding" => "Boarding",
            "delayed" => "Delayed",
            "completed" => "Completed",
            "cancelled" => "Cancelled",
            "archived" => "Archived",
            _ => string.Empty
        };
        return normalized.Length > 0;
    }

    private static bool TryNormalizeBookingStatus(string status, out string normalized)
    {
        normalized = status.Trim().ToLowerInvariant() switch
        {
            "pending" or "awaitingpayment" => "Pending",
            "confirmed" => "Confirmed",
            _ => string.Empty
        };
        return normalized.Length > 0;
    }

    private static bool TryNormalizeTicketStatus(string status, out string normalized)
    {
        normalized = status.Trim().ToLowerInvariant() switch
        {
            "valid" or "issued" => "Issued",
            "boarded" or "used" => "Used",
            "cancelled" => "Cancelled",
            "expired" => "Expired",
            _ => string.Empty
        };
        return normalized.Length > 0;
    }

    private static bool TryNormalizePaymentStatus(string status, out string normalized)
    {
        normalized = status.Trim().ToLowerInvariant() switch
        {
            "paid" or "successful" => "Successful",
            "pending" or "initiated" => "Pending",
            "failed" => "Failed",
            "cancelled" => "Cancelled",
            "refunded" => "Refunded",
            _ => string.Empty
        };
        return normalized.Length > 0;
    }

    private static int? ParseDurationMinutes(string? duration)
    {
        if (string.IsNullOrWhiteSpace(duration)) return null;
        if (int.TryParse(duration, out var minutes)) return minutes > 0 ? minutes : null;
        if (TimeSpan.TryParse(duration, CultureInfo.CurrentCulture, out var span))
            return span.TotalMinutes > 0 ? (int)span.TotalMinutes : null;
        return null;
    }

    private static bool TryParseTripTimes(
        TripRecordDto dto,
        SchemaRoute route,
        out DateTime departure,
        out DateTime arrival,
        out string? error)
    {
        error = null;
        var date = dto.DepartureDate.Date;
        if (!DateTime.TryParse($"{date:yyyy-MM-dd} {dto.DepartureTime}", CultureInfo.CurrentCulture, DateTimeStyles.None, out departure))
        {
            arrival = default;
            error = "Enter a valid departure date and time.";
            return false;
        }
        if (!string.IsNullOrWhiteSpace(dto.EstimatedArrival))
        {
            if (!DateTime.TryParse($"{date:yyyy-MM-dd} {dto.EstimatedArrival}", CultureInfo.CurrentCulture, DateTimeStyles.None, out arrival))
            {
                error = "Enter a valid expected arrival time.";
                return false;
            }
            if (arrival <= departure) arrival = arrival.AddDays(1);
        }
        else if (route.EstimatedDurationMinutes is > 0)
        {
            arrival = departure.AddMinutes(route.EstimatedDurationMinutes.Value);
        }
        else
        {
            arrival = default;
            error = "Enter an expected arrival time or configure a route duration.";
            return false;
        }
        if (arrival <= departure)
        {
            error = "Expected arrival must be later than departure.";
            return false;
        }
        return true;
    }

    private static string CreateReference(string prefix) =>
        $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 13, prefix.Length + 33)].ToUpperInvariant();

    private static string? EmptyToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ServiceResult<T> Success<T>(T? value, int statusCode, string message) =>
        new(true, statusCode, message, value);

    private static ServiceResult<T> Failure<T>(int statusCode, string message) =>
        new(false, statusCode, message);
}
