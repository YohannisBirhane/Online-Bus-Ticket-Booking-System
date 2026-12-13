using System.ComponentModel.DataAnnotations;

namespace BusTicketBooking.API.DTOs;

public sealed record BusRecordDto
{
    public required string BusCode { get; init; }
    [Required, MaxLength(30)]
    public required string PlateNumber { get; init; }
    [Required, MaxLength(60)]
    public required string Manufacturer { get; init; }
    [Required, MaxLength(60)]
    public required string Model { get; init; }
    [Required, MaxLength(30)]
    public required string BusType { get; init; }
    [Required, EmailAddress]
    public required string DriverEmail { get; init; }
    [Range(1, 200)]
    public int Capacity { get; init; }
    public DateTime RegistrationDate { get; init; }
    [MaxLength(40)]
    public string RegistrationInfo { get; init; } = string.Empty;
    [Required, MaxLength(30)]
    public required string Status { get; init; }
    public string AssignedTrip { get; init; } = "None / Available";
    [MaxLength(300)]
    public string Notes { get; init; } = string.Empty;
}

public sealed record RouteRecordDto
{
    public required string RouteCode { get; init; }
    [Required, MaxLength(120)]
    public required string RouteName { get; init; }
    [Required, MaxLength(80)]
    public required string Source { get; init; }
    [Required, MaxLength(80)]
    public required string Destination { get; init; }
    [Range(1, 5000)]
    public int DistanceKm { get; init; }
    [Required, MaxLength(40)]
    public required string EstimatedTime { get; init; }
    [Range(typeof(decimal), "0.01", "99999999")]
    public decimal BaseFare { get; init; }
    [MaxLength(200)]
    public string IntermediateStops { get; init; } = string.Empty;
    [Required, MaxLength(20)]
    public required string Status { get; init; }
    [MaxLength(300)]
    public string Description { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
}

public sealed record TripRecordDto
{
    public required string TripCode { get; init; }
    [Required]
    public required string RouteCode { get; init; }
    public string RouteName { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public string Destination { get; init; } = string.Empty;
    [Required]
    public required string BusPlateNumber { get; init; }
    public string DriverName { get; init; } = string.Empty;
    public string? DriverUsername { get; init; }
    public DateTime DepartureDate { get; init; }
    [Required, MaxLength(20)]
    public required string DepartureTime { get; init; }
    [MaxLength(20)]
    public string EstimatedArrival { get; init; } = string.Empty;
    [MaxLength(30)]
    public string GateNumber { get; init; } = string.Empty;
    [Range(1, 200)]
    public int TotalSeats { get; init; }
    public int BookedSeats { get; init; }
    public decimal Fare { get; init; }
    [Required, MaxLength(30)]
    public required string Status { get; init; }
    [MaxLength(300)]
    public string Notes { get; init; } = string.Empty;
}

public sealed record BookingRecordDto
{
    public required string BookingCode { get; init; }
    public required string PassengerName { get; init; }
    public required string PassengerPhone { get; init; }
    public string PassengerEmail { get; init; } = string.Empty;
    public required string RouteCode { get; init; }
    public string RouteName { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public string Destination { get; init; } = string.Empty;
    public DateTime TravelDate { get; init; }
    public required string DepartureTime { get; init; }
    public required string BusPlateNumber { get; init; }
    public List<int> Seats { get; init; } = [];
    public decimal FarePerSeat { get; init; }
    public decimal TotalAmount { get; init; }
    public decimal AmountPaid { get; init; }
    public required string BookingStatus { get; init; }
    public required string PaymentStatus { get; init; }
    public DateTime BookingDate { get; init; }
    public string Notes { get; init; } = string.Empty;
}

public sealed record TicketRecordDto
{
    public required string TicketCode { get; init; }
    public required string BookingCode { get; init; }
    public required string PassengerName { get; init; }
    public required string PassengerPhone { get; init; }
    public string PassengerEmail { get; init; } = string.Empty;
    public required string RouteCode { get; init; }
    public string RouteName { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public string Destination { get; init; } = string.Empty;
    public DateTime TravelDate { get; init; }
    public required string DepartureTime { get; init; }
    public required string GateNumber { get; init; }
    public required string BusPlateNumber { get; init; }
    public string BusModel { get; init; } = string.Empty;
    [Range(1, 200)]
    public int SeatNumber { get; init; }
    public decimal FareAmount { get; init; }
    [Required, MaxLength(20)]
    public required string Status { get; init; }
    public string SecurityVerificationCode { get; init; } = string.Empty;
    public DateTime IssuedDate { get; init; }
    public DateTime? BoardedTime { get; init; }
    public string VerifiedBy { get; init; } = string.Empty;
    public string PaymentStatus { get; init; } = string.Empty;
    public string IssuedByOfficer { get; init; } = string.Empty;
    public string LuggageAllowance { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
}

public sealed record PaymentRecordDto
{
    public required string ReceiptNumber { get; init; }
    public string BookingCode { get; init; } = string.Empty;
    public string TicketCode { get; init; } = string.Empty;
    public required string PassengerName { get; init; }
    public required string RouteName { get; init; }
    public decimal Amount { get; init; }
    public required string PaymentMethod { get; init; }
    public required string PaymentStatus { get; init; }
    public DateTime TransactionDate { get; init; }
    public string CashierName { get; init; } = string.Empty;
    public string Notes { get; init; } = string.Empty;
}

public sealed record CustomerInquiryDto
{
    public required string InquiryCode { get; init; }
    public required string PassengerName { get; init; }
    public required string ContactPhone { get; init; }
    public required string Category { get; init; }
    public required string Subject { get; init; }
    public required string Details { get; init; }
    public required string Status { get; init; }
    public DateTime RecordedDate { get; init; }
    public string AttendedBy { get; init; } = string.Empty;
    public string ResolutionNotes { get; init; } = string.Empty;
}

public sealed record VerifyTicketRequest(string Identifier, string OfficerName);

public sealed record OperationalPoliciesDto(
    bool AllowTicketCancellation,
    int CancellationNoticeHours,
    decimal RefundFeePercent,
    int SeatHoldMinutes,
    int MaxSeatsPerBooking,
    bool EnableCashPayments,
    bool EnableTelebirr,
    bool EnableCbeBirr,
    bool EnableChapa,
    bool EnableCardPayments,
    string Currency,
    bool AllowRefunds,
    bool MaintenanceMode);
