using System.Globalization;
using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using CustomerInquiryEntity = BusTicket.Data.Entities.ScriptSchema.CustomerInquiry;
using SchemaRoute = BusTicket.Data.Entities.ScriptSchema.Route;

namespace BusTicketBooking.API.Services;

public sealed partial class DesktopDataService
{
    private static BusRecordDto ToBusDto(Bus bus) => new()
    {
        BusCode = bus.BusId.ToString(CultureInfo.InvariantCulture),
        PlateNumber = bus.PlateNumber,
        Manufacturer = bus.Manufacturer ?? string.Empty,
        Model = bus.BusModel ?? string.Empty,
        BusType = bus.BusLevel?.LevelName ?? bus.BusType ?? string.Empty,
        Capacity = bus.SeatCapacity,
        DriverEmail = bus.Driver?.User?.Email ?? string.Empty,
        RegistrationDate = bus.ManufacturerYear.HasValue ? new DateTime(bus.ManufacturerYear.Value, 1, 1) : default,
        RegistrationInfo = bus.LicenseNumber ?? string.Empty,
        Status = bus.Status == "Available" ? "Active" : bus.Status,
        AssignedTrip = bus.Trips?.FirstOrDefault()?.TripId.ToString(CultureInfo.InvariantCulture) ?? "None / Available"
    };

    private static RouteRecordDto ToRouteDto(SchemaRoute route) => new()
    {
        RouteCode = route.RouteId.ToString(CultureInfo.InvariantCulture),
        RouteName = route.RouteName,
        Source = route.Origin,
        Destination = route.Destination,
        DistanceKm = route.DistanceKm.HasValue ? (int)route.DistanceKm.Value : 0,
        EstimatedTime = route.EstimatedDurationMinutes?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
        BaseFare = route.DriverAssignments?.Select(item => item.PricePerSeat).DefaultIfEmpty(0).Min() ?? 0,
        Status = "Active",
        Description = route.Description ?? string.Empty,
        CreatedAt = route.CreatedAt
    };

    private static TripRecordDto ToTripDto(Trip trip) => new()
    {
        TripCode = trip.TripId.ToString(CultureInfo.InvariantCulture),
        RouteCode = trip.RouteId.ToString(CultureInfo.InvariantCulture),
        RouteName = trip.Route.RouteName,
        Source = trip.Route.Origin,
        Destination = trip.Route.Destination,
        BusPlateNumber = trip.Bus.PlateNumber,
        DriverName = trip.Driver.User.FullName,
        DriverUsername = trip.Driver.User.Username,
        DepartureDate = trip.DepartureTime.Date,
        DepartureTime = trip.DepartureTime.ToString("HH:mm"),
        EstimatedArrival = trip.ExpectedArrival.ToString("HH:mm"),
        TotalSeats = trip.TripSeats.Count,
        BookedSeats = trip.TripSeats.Count(seat => seat.SeatStatus == "Booked" || seat.SeatStatus == "Held"),
        Fare = trip.DriverAssignment?.PricePerSeat ?? 0,
        Status = trip.TripStatus
    };

    private static BookingRecordDto ToBookingDto(Booking booking)
    {
        var successfulPayments = booking.Payments.Where(payment => payment.PaymentStatus == "Successful").ToList();
        var amountPaid = successfulPayments.Sum(payment => payment.Amount);
        var firstSeat = booking.BookingSeats.FirstOrDefault();
        return new BookingRecordDto
        {
            BookingCode = booking.BookingReference,
            PassengerName = booking.Passenger.FullName,
            PassengerPhone = booking.Passenger.PhoneNumber,
            PassengerEmail = booking.Passenger.Email,
            RouteCode = booking.Trip.RouteId.ToString(CultureInfo.InvariantCulture),
            RouteName = booking.Trip.Route.RouteName,
            Source = booking.Trip.Route.Origin,
            Destination = booking.Trip.Route.Destination,
            TravelDate = booking.Trip.DepartureTime.Date,
            DepartureTime = booking.Trip.DepartureTime.ToString("HH:mm"),
            BusPlateNumber = booking.Trip.Bus.PlateNumber,
            Seats = booking.BookingSeats.Select(seat => int.TryParse(seat.TripSeat.SeatNumber, out var number) ? number : 0)
                .Where(number => number > 0).ToList(),
            FarePerSeat = firstSeat?.SeatPrice ?? 0,
            TotalAmount = booking.TotalAmount,
            AmountPaid = amountPaid,
            BookingStatus = booking.BookingStatus,
            PaymentStatus = amountPaid >= booking.TotalAmount && booking.TotalAmount > 0 ? "Paid" : amountPaid > 0 ? "Partial" : "Unpaid",
            BookingDate = booking.BookedAt
        };
    }

    private static TicketRecordDto ToTicketDto(Ticket ticket)
    {
        var booking = ticket.BookingSeat.Booking;
        var trip = booking.Trip;
        string paymentStatus = booking.Payments.Any(payment => payment.PaymentStatus == "Successful")
            ? "Paid"
            : booking.Payments.Any(payment => payment.PaymentStatus == "Refunded")
                ? "Refunded"
                : "Pending";

        return new TicketRecordDto
        {
            TicketCode = ticket.TicketNumber,
            BookingCode = booking.BookingReference,
            PassengerName = booking.Passenger.FullName,
            PassengerPhone = booking.Passenger.PhoneNumber,
            PassengerEmail = booking.Passenger.Email,
            RouteCode = trip.RouteId.ToString(CultureInfo.InvariantCulture),
            RouteName = trip.Route.RouteName,
            Source = trip.Route.Origin,
            Destination = trip.Route.Destination,
            TravelDate = trip.DepartureTime.Date,
            DepartureTime = trip.DepartureTime.ToString("HH:mm"),
            GateNumber = string.Empty,
            BusPlateNumber = trip.Bus.PlateNumber,
            BusModel = trip.Bus.BusModel ?? string.Empty,
            SeatNumber = int.TryParse(ticket.BookingSeat.TripSeat.SeatNumber, out var number) ? number : 0,
            FareAmount = ticket.BookingSeat.SeatPrice,
            Status = ticket.TicketStatus switch
            {
                "Used" or "Scanned" => "Boarded",
                "Issued" => "Valid",
                _ => ticket.TicketStatus
            },
            SecurityVerificationCode = ticket.QrCodeToken.ToString(),
            IssuedDate = DateTime.SpecifyKind(ticket.IssuedAt, DateTimeKind.Utc),
            BoardedTime = ticket.UsedAt.HasValue ? DateTime.SpecifyKind(ticket.UsedAt.Value, DateTimeKind.Utc) : null,
            VerifiedBy = ticket.TicketScan?.ScannedByNavigation.FullName ?? string.Empty,
            PaymentStatus = paymentStatus,
            IssuedByOfficer = ticket.IssuedByUser?.FullName ?? string.Empty
        };
    }

    private static PaymentRecordDto ToPaymentDto(Payment payment)
    {
        var ticketNumbers = payment.Booking.BookingSeats
            .Select(seat => seat.Ticket?.TicketNumber)
            .Where(number => !string.IsNullOrWhiteSpace(number))
            .Distinct(StringComparer.OrdinalIgnoreCase);

        return new PaymentRecordDto
        {
            ReceiptNumber = payment.TransactionReference ?? payment.PaymentId.ToString(CultureInfo.InvariantCulture),
            BookingCode = payment.Booking.BookingReference,
            TicketCode = string.Join(", ", ticketNumbers),
            PassengerName = payment.Booking.Passenger.FullName,
            RouteName = payment.Booking.Trip.Route.RouteName,
            Amount = payment.Amount,
            PaymentMethod = payment.PaymentProvider,
            PaymentStatus = payment.PaymentStatus,
            TransactionDate = DateTime.SpecifyKind(payment.PaidAt ?? payment.CreatedAt, DateTimeKind.Utc),
            CashierName = payment.RecordedByUser?.FullName ?? string.Empty
        };
    }

    private static CustomerInquiryDto ToInquiryDto(CustomerInquiryEntity inquiry) => new()
    {
        InquiryCode = inquiry.InquiryCode,
        PassengerName = inquiry.PassengerName,
        ContactPhone = inquiry.ContactPhone,
        Category = inquiry.Category,
        Subject = inquiry.Subject,
        Details = inquiry.Details,
        Status = inquiry.Status,
        RecordedDate = inquiry.RecordedAt,
        AttendedBy = inquiry.AttendedBy ?? string.Empty,
        ResolutionNotes = inquiry.ResolutionNotes ?? string.Empty
    };
}
