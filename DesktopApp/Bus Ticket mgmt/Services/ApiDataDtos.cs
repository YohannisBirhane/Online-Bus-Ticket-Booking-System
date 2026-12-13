namespace Bus_Ticket_mgmt.Services
{
    public class ApiDriverDto
    {
        public Guid DriverId { get; set; }
        public Guid UserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? LicenseNumber { get; set; }
        public string? LicenseCategory { get; set; }
        public string Username { get; set; } = string.Empty;
        public string AccountStatus { get; set; } = string.Empty;
        public DateTimeOffset RegisteredAt { get; set; }
    }

    public class ApiCreateDriverDto
    {
        public string FullName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string LicenseNumber { get; set; } = string.Empty;
        public string LicenseCategory { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string AccountStatus { get; set; } = "Active";
    }

    public class ApiUpdateDriverDto
    {
        public string FullName { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string LicenseNumber { get; set; } = string.Empty;
        public string LicenseCategory { get; set; } = string.Empty;
    }

    public class ApiUpdateDriverStatusDto
    {
        public string AccountStatus { get; set; } = "Active";
    }

    public class ApiResetDriverPasswordDto
    {
        public string NewPassword { get; set; } = string.Empty;
        public string ConfirmNewPassword { get; set; } = string.Empty;
    }

    public class ApiBusDto
    {
        public string BusCode { get; set; } = string.Empty;
        public string PlateNumber { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = string.Empty;
        public string Model { get; set; } = string.Empty;
        public string BusType { get; set; } = string.Empty;
        public string DriverEmail { get; set; } = string.Empty;
        public int Capacity { get; set; }
        public DateTime RegistrationDate { get; set; }
        public string RegistrationInfo { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string AssignedTrip { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
    }

    public class ApiRouteDto
    {
        public string RouteCode { get; set; } = string.Empty;
        public string RouteName { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public string Destination { get; set; } = string.Empty;
        public int DistanceKm { get; set; }
        public string EstimatedTime { get; set; } = string.Empty;
        public decimal BaseFare { get; set; }
        public string IntermediateStops { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class ApiTripDto
    {
        public string TripCode { get; set; } = string.Empty;
        public string RouteCode { get; set; } = string.Empty;
        public string RouteName { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public string Destination { get; set; } = string.Empty;
        public string BusPlateNumber { get; set; } = string.Empty;
        public string DriverName { get; set; } = string.Empty;
        public string? DriverUsername { get; set; }
        public DateTime DepartureDate { get; set; }
        public string DepartureTime { get; set; } = string.Empty;
        public string EstimatedArrival { get; set; } = string.Empty;
        public string GateNumber { get; set; } = string.Empty;
        public int TotalSeats { get; set; }
        public int BookedSeats { get; set; }
        public decimal Fare { get; set; }
        public string Status { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
    }

    public class ApiBookingDto
    {
        public string BookingCode { get; set; } = string.Empty;
        public string PassengerName { get; set; } = string.Empty;
        public string PassengerPhone { get; set; } = string.Empty;
        public string PassengerEmail { get; set; } = string.Empty;
        public string RouteCode { get; set; } = string.Empty;
        public string RouteName { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public string Destination { get; set; } = string.Empty;
        public DateTime TravelDate { get; set; }
        public string DepartureTime { get; set; } = string.Empty;
        public string BusPlateNumber { get; set; } = string.Empty;
        public List<int> Seats { get; set; } = new List<int>();
        public decimal FarePerSeat { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal AmountPaid { get; set; }
        public string BookingStatus { get; set; } = string.Empty;
        public string PaymentStatus { get; set; } = string.Empty;
        public DateTime BookingDate { get; set; }
        public string Notes { get; set; } = string.Empty;
    }

    public class ApiTicketDto
    {
        public string TicketCode { get; set; } = string.Empty;
        public string BookingCode { get; set; } = string.Empty;
        public string PassengerName { get; set; } = string.Empty;
        public string PassengerPhone { get; set; } = string.Empty;
        public string PassengerEmail { get; set; } = string.Empty;
        public string RouteCode { get; set; } = string.Empty;
        public string RouteName { get; set; } = string.Empty;
        public string Source { get; set; } = string.Empty;
        public string Destination { get; set; } = string.Empty;
        public DateTime TravelDate { get; set; }
        public string DepartureTime { get; set; } = string.Empty;
        public string GateNumber { get; set; } = string.Empty;
        public string BusPlateNumber { get; set; } = string.Empty;
        public string BusModel { get; set; } = string.Empty;
        public int SeatNumber { get; set; }
        public decimal FareAmount { get; set; }
        public string Status { get; set; } = string.Empty;
        public string SecurityVerificationCode { get; set; } = string.Empty;
        public DateTime IssuedDate { get; set; }
        public DateTime? BoardedTime { get; set; }
        public string VerifiedBy { get; set; } = string.Empty;
        public string LuggageAllowance { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
    }

    public class ApiVerifyTicketDto
    {
        public string Identifier { get; set; } = string.Empty;
        public string OfficerName { get; set; } = string.Empty;
    }

    public class ApiPaymentDto
    {
        public string ReceiptNumber { get; set; } = string.Empty;
        public string BookingCode { get; set; } = string.Empty;
        public string TicketCode { get; set; } = string.Empty;
        public string PassengerName { get; set; } = string.Empty;
        public string RouteName { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string PaymentStatus { get; set; } = string.Empty;
        public DateTime TransactionDate { get; set; }
        public string CashierName { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
    }

    public class ApiInquiryDto
    {
        public string InquiryCode { get; set; } = string.Empty;
        public string PassengerName { get; set; } = string.Empty;
        public string ContactPhone { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime RecordedDate { get; set; }
        public string AttendedBy { get; set; } = string.Empty;
        public string ResolutionNotes { get; set; } = string.Empty;
    }
}
