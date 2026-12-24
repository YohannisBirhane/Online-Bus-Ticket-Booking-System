using System.Globalization;
using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.EntityFrameworkCore;

namespace BusTicketBooking.API.Services;

public sealed partial class DesktopDataService
{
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
        if (ticket.TicketStatus is "Used" or "Scanned" && status is not ("Used" or "Scanned"))
            return Failure<TicketRecordDto>(StatusCodes.Status409Conflict, "A scanned/used ticket cannot be changed back to another status.");
        ticket.TicketStatus = status;
        ticket.UsedAt = status is "Used" or "Scanned" ? ticket.UsedAt ?? DateTime.UtcNow : null;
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
        if (ticket.TicketStatus is "Used" or "Scanned") return Failure<TicketRecordDto>(StatusCodes.Status409Conflict, "This ticket has already been scanned.");
        ticket.TicketStatus = "Scanned";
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
        if (ticket.TicketStatus is "Used" or "Scanned") return Failure<TicketRecordDto>(StatusCodes.Status409Conflict, "A scanned/used ticket cannot be cancelled.");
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
}
