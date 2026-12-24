using System.Text.Json.Serialization;

namespace BusTicketBooking.API.DTOs;

public sealed record PassengerSignUpRequest(
    [property: JsonPropertyName("full_name")] string? FullName,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("password")] string? Password,
    [property: JsonPropertyName("phone_number")] string? PhoneNumber);

public sealed record SignUpResponse(
    [property: JsonPropertyName("success")] bool Success,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("user_id")] Guid? UserId);

public sealed record ProfileResponse(
    string FullName,
    string Email,
    string PhoneNumber,
    string Role);

public sealed record ProfileUpdateRequest(
    string? FullName,
    string? PhoneNumber,
    string? Email);

public sealed record MobileChangePasswordRequest(
    string? OldPassword,
    string? NewPassword);

public sealed record DriverAssignmentResponse(
    long BusId,
    string BusName,
    string BusModel,
    string BusLevel,
    int SeatCapacity,
    string PlateNumber,
    long RouteId,
    string Origin,
    string Destination,
    decimal PricePerSeat,
    string DriverName,
    string DriverPhone);

public sealed record PassengerManifestEntry(
    string PassengerName,
    string PhoneNumber,
    string SeatNumber,
    string TicketNumber,
    bool IsBoarded,
    int TotalTicketsForPassenger);

public sealed record DriverTripResponse(
    string TripId,
    string Origin,
    string Destination,
    string BusName,
    string BusLevel,
    int SeatCapacity,
    DateTimeOffset DepartureTime,
    DateTimeOffset ExpectedArrival,
    decimal Fare,
    string Status,
    string? DelayReason,
    int SeatsAvailable,
    IReadOnlyList<PassengerManifestEntry> Passengers);

public sealed record LineupEntryResponse(
    long LineupId,
    long RouteId,
    string RouteName,
    string DriverId,
    string DriverName,
    string DriverPhone,
    string BusName,
    string PlateNumber,
    int QueuePosition,
    string Status,
    bool HasActiveTrip,
    DateTimeOffset EnteredAt);

public sealed record DriverLineupStatusResponse(
    bool InLineup,
    bool IsActive,
    int QueuePosition,
    int DriversAheadCount,
    long? RouteId,
    string? RouteName,
    IReadOnlyList<LineupEntryResponse> RouteQueue);

public sealed record DriverDashboardResponse(
    ProfileResponse Profile,
    DriverAssignmentResponse Assignment,
    IReadOnlyList<DriverTripResponse> Trips,
    DriverLineupStatusResponse Lineup);

public sealed record CreateTripRequest(
    DateTimeOffset DepartureTime,
    DateTimeOffset ExpectedArrival);

public sealed record VerifyTicketMobileRequest(
    string? TicketNumber,
    string? TripId);

public sealed record TicketVerificationResponse(
    bool Valid,
    string Status,
    string Message,
    string TicketNumber,
    string? PassengerName = null,
    int? SeatNumber = null,
    string? TripId = null,
    bool AlreadyBoarded = false);

public sealed record UpdateTripStatusMobileRequest(
    string? Status,
    string? DelayReason);

public sealed record PassengerTripResponse(
    string TripId,
    long RouteId,
    string Origin,
    string Destination,
    string BusName,
    string BusLevel,
    int SeatCapacity,
    DateTimeOffset DepartureTime,
    DateTimeOffset ExpectedArrival,
    decimal Fare,
    int SeatsAvailable,
    IReadOnlyList<int> OccupiedSeats,
    string DriverName,
    string DriverPhone);

public sealed record ReserveSeatRequest(int SeatNumber);

public sealed record ReserveSeatsBatchRequest(IReadOnlyList<int> SeatNumbers);

public sealed record ReservationResponse(
    string ReservationId,
    string TripId,
    int SeatNumber,
    decimal TotalAmount,
    string Status,
    DateTimeOffset? ReservedUntil,
    string? TicketNumber,
    string? PlateNumber);

public sealed record BatchReservationResponse(
    string TripId,
    IReadOnlyList<ReservationResponse> Reservations,
    decimal TotalAmount,
    string Status,
    DateTimeOffset? ReservedUntil,
    string? PlateNumber);

public sealed record SimulatePaymentRequest(bool Succeeded);

public sealed record BatchSimulatePaymentRequest(
    IReadOnlyList<string> ReservationIds,
    bool Succeeded);

public sealed record PaymentMethodOptionResponse(
    string Code,
    string Label,
    string Description);

public sealed record InitializeChapaPaymentRequest(
    IReadOnlyList<string> ReservationIds,
    string? PaymentMethod = null);

public sealed record InitializeChapaPaymentResponse(
    string TxRef,
    string CheckoutUrl,
    string ReturnUrlPrefix,
    decimal TotalAmount,
    DateTimeOffset ExpiresAt);

public sealed record VerifyChapaPaymentRequest(
    string TxRef);

public sealed record PassengerTicketResponse(
    string TicketId,
    string TicketNumber,
    string TripId,
    string Origin,
    string Destination,
    string BusName,
    string BusLevel,
    string PlateNumber,
    string SeatNumber,
    int SeatsBought,
    decimal TotalAmount,
    DateTimeOffset IssuedAt,
    DateTimeOffset DepartureTime,
    string TicketStatus,
    decimal RefundFeePercent = 0m,
    bool AllowRefunds = true);

public sealed record RouteOptionResponse(
    long RouteId,
    string RouteName,
    string Origin,
    string Destination);

public sealed record StationDriverOptionResponse(
    string DriverId,
    string UserId,
    string FullName,
    string PhoneNumber,
    string BusName,
    string PlateNumber,
    long CurrentRouteId,
    string CurrentRouteName,
    bool HasActiveTrip,
    bool InLineup,
    int? LineupPosition);

public sealed record RouteLineupGroupResponse(
    long RouteId,
    string RouteName,
    string Origin,
    string Destination,
    bool HasActiveTrip,
    string? ActiveDriverName,
    IReadOnlyList<LineupEntryResponse> Queue);

public sealed record LineupManagerDashboardResponse(
    ProfileResponse Profile,
    IReadOnlyList<RouteOptionResponse> Routes,
    IReadOnlyList<StationDriverOptionResponse> Drivers,
    IReadOnlyList<RouteLineupGroupResponse> RouteLineups);

public sealed record CheckInDriverRequest(
    string? DriverId,
    long RouteId);

public sealed record NotificationResponse(
    long NotificationId,
    string Title,
    string Message,
    string NotificationType,
    bool IsRead,
    DateTimeOffset CreatedAt);

public sealed record NotificationBoardResponse(
    int UnreadCount,
    IReadOnlyList<NotificationResponse> Notifications);

public sealed record FeedbackRecipientDriverResponse(
    string UserId,
    string DriverName,
    string PlateNumber,
    string RouteName);

public sealed record FeedbackItemResponse(
    long FeedbackId,
    string SenderName,
    string SenderRole,
    string RecipientName,
    string RecipientRole,
    int Rating,
    string? Subject,
    string Comment,
    DateTimeOffset CreatedAt);

public sealed record SendFeedbackRequest(
    string? RecipientType,
    string? RecipientUserId,
    int Rating,
    string? Subject,
    string? Comment,
    long? TripId);

public sealed record FeedbackBoardResponse(
    IReadOnlyList<FeedbackRecipientDriverResponse> AvailableDrivers,
    IReadOnlyList<FeedbackItemResponse> ReceivedFeedbacks,
    IReadOnlyList<FeedbackItemResponse> SentFeedbacks);
