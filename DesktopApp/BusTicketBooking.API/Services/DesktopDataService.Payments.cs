using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.EntityFrameworkCore;

namespace BusTicketBooking.API.Services;

public sealed partial class DesktopDataService
{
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
                ticket.BookingSeat.BookingId == payment.BookingId &&
                (ticket.TicketStatus == "Used" || ticket.TicketStatus == "Scanned"), cancellationToken))
            return Failure<PaymentRecordDto>(StatusCodes.Status409Conflict, "A booking with scanned or used tickets cannot be refunded.");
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
}
