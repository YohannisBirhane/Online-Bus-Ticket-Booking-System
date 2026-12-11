namespace BusBooking.Api.Contracts;

public sealed record DriverWorkspaceResponse(
    DriverAssignmentSummary? Assignment,
    IReadOnlyList<DriverTripSummary> Trips);

public sealed record DriverAssignmentSummary(
    string DriverName,
    string PhoneNumber,
    string Email,
    string LicenseNumber,
    DateTime? LicenseExpiry,
    string BusPlateNumber,
    string? BusName,
    string BusLevel,
    int SeatCapacity,
    string Origin,
    string Destination,
    decimal PricePerSeat,
    int? EstimatedDurationMinutes);

public sealed record DriverTripSummary(
    long TripId,
    string Origin,
    string Destination,
    string BusName,
    string BusPlateNumber,
    decimal PricePerSeat,
    DateTime DepartureTime,
    DateTime ExpectedArrival,
    string TripStatus,
    int SeatCapacity,
    int SeatsRemaining,
    int SeatsHeld,
    int TicketsSold,
    double AverageRating,
    int FeedbackCount,
    IReadOnlyList<DriverPassengerSummary> Passengers,
    IReadOnlyList<TripFeedbackSummary> Feedbacks);

public sealed record DriverPassengerSummary(
    Guid PassengerId,
    string FullName,
    string PhoneNumber,
    string Email,
    string BookingReference,
    int TicketCount,
    decimal TotalPaid,
    string SeatNumbers);

public sealed record CreateDriverTripRequest(
    DateTimeOffset? DepartureTime,
    DateTimeOffset? ExpectedArrival);
