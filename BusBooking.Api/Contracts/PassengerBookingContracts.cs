namespace BusBooking.Api.Contracts;

public sealed record PassengerRouteSummary(
    long RouteId,
    string RouteName,
    string Origin,
    string Destination,
    decimal? DistanceKm,
    int? EstimatedDurationMinutes);

public sealed record PassengerTripSummary(
    long TripId,
    string RouteName,
    string Origin,
    string Destination,
    DateTime DepartureTime,
    DateTime ExpectedArrival,
    string BusName,
    string BusPlateNumber,
    string BusLevel,
    int SeatCapacity,
    int SeatsAvailable,
    int SeatsHeld,
    decimal PricePerSeat,
    string DriverName,
    double AverageRating,
    int FeedbackCount);

public sealed record TripSeatSummary(
    long TripSeatId,
    string SeatNumber,
    string SeatStatus,
    DateTime? HoldExpiresAt,
    bool HeldByCurrentUser);

public sealed record CreateSeatHoldRequest(
    int SeatCount,
    IReadOnlyList<string>? SeatNumbers = null);

public sealed record SeatHoldResponse(
    long BookingId,
    long TripId,
    string Origin,
    string Destination,
    DateTime DepartureTime,
    string BookingReference,
    DateTime ExpiresAt,
    int SeatCount,
    string SeatNumbers,
    decimal PricePerSeat,
    decimal TotalAmount);

public sealed record CompletePaymentRequest(
    string? PaymentMethod = null);

public sealed record PassengerTicketSummary(
    long TicketId,
    long TripId,
    string TicketNumber,
    Guid QrCodeToken,
    string BookingReference,
    string RouteName,
    string Origin,
    string Destination,
    DateTime DepartureTime,
    DateTime ExpectedArrival,
    string BusName,
    string BusPlateNumber,
    string BusLevel,
    string SeatNumber,
    decimal Price,
    string TicketStatus);

public sealed record SimulatedPaymentResponse(
    string BookingReference,
    string PaymentMethod,
    decimal TotalAmount,
    IReadOnlyList<PassengerTicketSummary> Tickets);
