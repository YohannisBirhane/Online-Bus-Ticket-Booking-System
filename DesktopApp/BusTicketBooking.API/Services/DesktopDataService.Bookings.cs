using System.Globalization;
using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.EntityFrameworkCore;

namespace BusTicketBooking.API.Services;

public sealed partial class DesktopDataService
{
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
        if (booking.BookingSeats.Any(seat => seat.Ticket?.TicketStatus is "Used" or "Scanned"))
            return Failure<BookingRecordDto>(StatusCodes.Status409Conflict, "A booking with scanned or used tickets cannot be cancelled.");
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
}
