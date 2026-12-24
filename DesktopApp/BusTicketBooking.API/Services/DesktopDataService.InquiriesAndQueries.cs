using System.Globalization;
using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.EntityFrameworkCore;
using CustomerInquiryEntity = BusTicket.Data.Entities.ScriptSchema.CustomerInquiry;
using SchemaRoute = BusTicket.Data.Entities.ScriptSchema.Route;

namespace BusTicketBooking.API.Services;

public sealed partial class DesktopDataService
{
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
}
