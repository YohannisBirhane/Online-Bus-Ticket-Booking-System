using BusTicket.Data.Context.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.EntityFrameworkCore;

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

public sealed partial class DesktopDataService(ScriptDbContext context) : IDesktopDataService
{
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
}
