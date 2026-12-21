namespace BusBooking.Api.Contracts;

public sealed record LoginRequest(string? Email, string? Password);

public sealed record LoginResponse(
    bool Success,
    string Message,
    string? AccessToken,
    DateTimeOffset? ExpiresAt,
    string? UserId,
    string? FullName,
    string? Email,
    string? PhoneNumber,
    string? Role);

public sealed record ProfileResponse(
    string FullName,
    string Email,
    string PhoneNumber,
    string Role);

public sealed record ProfileUpdateRequest(
    string? FullName,
    string? PhoneNumber,
    string? Email);

public sealed record ChangePasswordRequest(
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
    int SeatNumber,
    string TicketNumber,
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
    int SeatsAvailable,
    IReadOnlyList<PassengerManifestEntry> Passengers);

public sealed record DriverDashboardResponse(
    ProfileResponse Profile,
    DriverAssignmentResponse Assignment,
    IReadOnlyList<DriverTripResponse> Trips);

public sealed record CreateTripRequest(
    DateTimeOffset DepartureTime,
    DateTimeOffset ExpectedArrival);

public sealed record PassengerTripResponse(
    string TripId,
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

public sealed record PassengerTicketResponse(
    string TicketId,
    string TicketNumber,
    string TripId,
    string Origin,
    string Destination,
    string BusName,
    string BusLevel,
    string PlateNumber,
    int SeatNumber,
    int SeatsBought,
    decimal TotalAmount,
    DateTimeOffset IssuedAt,
    DateTimeOffset DepartureTime,
    string TicketStatus);
