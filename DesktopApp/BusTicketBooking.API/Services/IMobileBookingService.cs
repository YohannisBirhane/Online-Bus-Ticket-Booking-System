using BusTicketBooking.API.DTOs;

namespace BusTicketBooking.API.Services;

public interface IMobileBookingService
{
    Task<DriverDashboardResponse> GetDriverDashboardAsync(Guid userId, CancellationToken cancellationToken);
    Task<DriverTripResponse> CreateTripAsync(Guid userId, CreateTripRequest request, CancellationToken cancellationToken);
    Task DeleteTripAsync(Guid userId, long tripId, CancellationToken cancellationToken);
    Task<TicketVerificationResponse> VerifyTicketAsync(Guid userId, VerifyTicketMobileRequest request, CancellationToken cancellationToken);
    Task<DriverTripResponse> UpdateTripStatusAsync(Guid userId, long tripId, UpdateTripStatusMobileRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<PassengerTripResponse>> GetPassengerTripsAsync(CancellationToken cancellationToken);
    Task<ReservationResponse> ReserveSeatAsync(Guid passengerId, long tripId, int seatNumber, CancellationToken cancellationToken);
    Task<BatchReservationResponse> ReserveSeatsBatchAsync(Guid passengerId, long tripId, IReadOnlyList<int> seatNumbers, CancellationToken cancellationToken);
    Task<ReservationResponse> SimulatePaymentAsync(Guid passengerId, long bookingId, bool succeeded, CancellationToken cancellationToken);
    Task<BatchReservationResponse> SimulatePaymentBatchAsync(Guid passengerId, IReadOnlyList<string> reservationIds, bool succeeded, CancellationToken cancellationToken);
    Task<IReadOnlyList<PaymentMethodOptionResponse>> GetPassengerPaymentMethodsAsync(CancellationToken cancellationToken);
    Task<InitializeChapaPaymentResponse> InitializeChapaPaymentAsync(Guid passengerId, IReadOnlyList<string> reservationIds, string? paymentMethod, CancellationToken cancellationToken);
    Task<BatchReservationResponse> VerifyChapaPaymentAsync(Guid passengerId, string txRef, CancellationToken cancellationToken);
    Task<IReadOnlyList<PassengerTicketResponse>> GetPassengerTicketsAsync(Guid passengerId, CancellationToken cancellationToken);
    Task DeletePassengerTicketAsync(Guid passengerId, long ticketId, CancellationToken cancellationToken);
    Task<ProfileResponse> GetUserProfileAsync(Guid userId, CancellationToken cancellationToken);
    Task<ProfileResponse> UpdateProfileAsync(Guid userId, ProfileUpdateRequest request, CancellationToken cancellationToken);
    Task ChangePasswordAsync(Guid userId, MobileChangePasswordRequest request, CancellationToken cancellationToken);
    Task<IReadOnlyList<RouteOptionResponse>> GetRoutesAsync(CancellationToken cancellationToken);
    Task<LineupManagerDashboardResponse> GetLineupManagerDashboardAsync(Guid userId, CancellationToken cancellationToken);
    Task<LineupManagerDashboardResponse> CheckInDriverToLineupAsync(Guid managerUserId, CheckInDriverRequest request, CancellationToken cancellationToken);
    Task<LineupManagerDashboardResponse> RemoveDriverFromLineupAsync(Guid managerUserId, long lineupId, CancellationToken cancellationToken);
    Task<NotificationBoardResponse> GetNotificationsAsync(Guid userId, CancellationToken cancellationToken);
    Task MarkNotificationReadAsync(Guid userId, long notificationId, CancellationToken cancellationToken);
    Task MarkAllNotificationsReadAsync(Guid userId, CancellationToken cancellationToken);
    Task DeleteNotificationAsync(Guid userId, long notificationId, CancellationToken cancellationToken);
    Task DeleteAllNotificationsAsync(Guid userId, CancellationToken cancellationToken);
    Task GenerateUpcomingTripNotificationsAsync(CancellationToken cancellationToken);
    Task<FeedbackBoardResponse> GetFeedbackBoardAsync(Guid userId, CancellationToken cancellationToken);
    Task<FeedbackItemResponse> SendFeedbackAsync(Guid senderUserId, string senderRole, SendFeedbackRequest request, CancellationToken cancellationToken);
}
