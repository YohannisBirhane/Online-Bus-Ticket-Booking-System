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

public sealed record ProfileUpdateRequest(string? FullName, string? PhoneNumber);

public sealed record DriverAssignmentResponse(
    int BusId,
    string BusName,
    string BusModel,
    string BusLevel,
    int SeatCapacity,
    int RouteId,
    string Origin,
    string Destination,
    decimal BasePrice);

public sealed record PassengerManifestEntry(
    string FullName,
    string PhoneNumber,
    int SeatNumber,
    string TicketNumber);

public sealed record DriverTripResponse(
    string TripId,
    string Origin,
    string Destination,
    string BusName,
    string BusLevel,
    int SeatCapacity,
    DateTimeOffset DepartureTime,
    decimal Fare,
    string Status,
    int SeatsAvailable,
    IReadOnlyList<PassengerManifestEntry> Passengers);

public sealed record DriverDashboardResponse(
    ProfileResponse Profile,
    DriverAssignmentResponse Assignment,
    IReadOnlyList<DriverTripResponse> Trips);

public sealed record CreateTripRequest(DateTimeOffset DepartureTime, decimal Fare);

public sealed record PassengerTripResponse(
    string TripId,
    string Origin,
    string Destination,
    string BusName,
    string BusLevel,
    int SeatCapacity,
    DateTimeOffset DepartureTime,
    decimal Fare,
    int SeatsAvailable,
    IReadOnlyList<int> OccupiedSeats,
    string DriverName,
    string DriverPhone);

public sealed record ReserveSeatRequest(int SeatNumber);

public sealed record ReservationResponse(
    string ReservationId,
    string TripId,
    int SeatNumber,
    string Status,
    DateTimeOffset? ReservedUntil,
    string? TicketNumber);

public sealed record SimulatePaymentRequest(bool Succeeded);
