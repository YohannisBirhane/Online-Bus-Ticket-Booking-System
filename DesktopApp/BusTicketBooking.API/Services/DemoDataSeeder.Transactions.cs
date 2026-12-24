using BusTicket.Data.Entities.ScriptSchema;
using Microsoft.EntityFrameworkCore;
using RouteEntity = BusTicket.Data.Entities.ScriptSchema.Route;
using ScriptUser = BusTicket.Data.Entities.ScriptSchema.User;

namespace BusTicketBooking.API.Services;

public sealed partial class DemoDataSeeder
{
    private async Task SeedOperationalTransactionsAsync(
        ScriptUser admin,
        List<ScriptUser> officers,
        List<ScriptUser> passengers,
        List<ScriptUser> driverUsers,
        List<Driver> drivers,
        List<RouteEntity> routes,
        List<Bus> buses,
        decimal[] fares,
        CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var scheduledTrips = new List<Trip>();

        for (var i = 0; i < buses.Count; i++)
        {
            var dep = now.AddHours(3 + i * 3);
            var arr = dep.AddMinutes(routes[i].EstimatedDurationMinutes ?? 180);
            scheduledTrips.Add(await EnsureTripWithSeatsAsync(routes[i].RouteId, buses[i].BusId, drivers[i].DriverId, admin.UserId, buses[i].SeatCapacity, dep, arr, "Scheduled", ct));
        }

        // Additional upcoming scheduled trips on popular routes + Completed/Delayed trips for history.
        scheduledTrips.Add(await EnsureTripWithSeatsAsync(routes[0].RouteId, buses[0].BusId, drivers[0].DriverId, admin.UserId, buses[0].SeatCapacity, now.AddDays(1).AddHours(2), now.AddDays(1).AddHours(5), "Scheduled", ct));
        scheduledTrips.Add(await EnsureTripWithSeatsAsync(routes[2].RouteId, buses[2].BusId, drivers[2].DriverId, admin.UserId, buses[2].SeatCapacity, now.AddDays(1).AddHours(6), now.AddDays(1).AddHours(15), "Scheduled", ct));
        var completedTrip = await EnsureTripWithSeatsAsync(routes[4].RouteId, buses[4].BusId, drivers[4].DriverId, admin.UserId, buses[4].SeatCapacity, now.AddDays(-2), now.AddDays(-2).AddHours(2), "Completed", ct);
        var delayedTrip = await EnsureTripWithSeatsAsync(routes[1].RouteId, buses[1].BusId, drivers[1].DriverId, admin.UserId, buses[1].SeatCapacity, now.AddHours(1), now.AddHours(4), "Delayed", ct);

        await EnsureBookedTicketAsync("BK-DEMO-001", "TKT-DEMO-1001", "TXN-DEMO-1001", scheduledTrips[0], passengers[0].UserId, officers[0].UserId, 1, fares[0], "Cash", "Successful", "Issued", ct);
        await EnsureBookedTicketAsync("BK-DEMO-002", "TKT-DEMO-1002", "TXN-DEMO-1002", scheduledTrips[0], passengers[1].UserId, null, 2, fares[0], "Telebirr", "Successful", "Issued", ct);
        await EnsureBookedTicketAsync("BK-DEMO-003", "TKT-DEMO-1003", "TXN-DEMO-1003", scheduledTrips[1], passengers[2].UserId, null, 3, fares[1], "CBE Birr", "Successful", "Issued", ct);
        await EnsureBookedTicketAsync("BK-DEMO-004", "TKT-DEMO-1004", "TXN-DEMO-1004", scheduledTrips[2], passengers[3].UserId, null, 1, fares[2], "Chapa", "Successful", "Issued", ct);
        await EnsureBookedTicketAsync("BK-DEMO-005", "TKT-DEMO-1005", "TXN-DEMO-1005", scheduledTrips[3], passengers[4].UserId, officers[1].UserId, 4, fares[3], "Card", "Successful", "Issued", ct);
        await EnsureBookedTicketAsync("BK-DEMO-006", "TKT-DEMO-1006", "TXN-DEMO-1006", scheduledTrips[4], passengers[5].UserId, officers[0].UserId, 2, fares[4], "Telebirr", "Successful", "Issued", ct);
        await EnsureBookedTicketAsync("BK-DEMO-007", "TKT-DEMO-1007", "TXN-DEMO-1007", completedTrip, passengers[0].UserId, officers[1].UserId, 5, fares[4], "Cash", "Successful", "Used", ct);
        await EnsureBookedTicketAsync("BK-DEMO-008", "TKT-DEMO-1008", "TXN-DEMO-1008", scheduledTrips[5], passengers[1].UserId, null, 6, fares[5], "Chapa", "Refunded", "Cancelled", ct);
        await EnsurePendingPaymentBookingAsync("BK-DEMO-009", "TXN-DEMO-1009", scheduledTrips[0], passengers[2].UserId, 7, fares[0], "Chapa", "Pending", ct);
        await EnsurePendingPaymentBookingAsync("BK-DEMO-010", "TXN-DEMO-1010", scheduledTrips[3], passengers[3].UserId, 8, fares[3], "Telebirr", "Failed", ct);

        await EnsureNotificationAsync(passengers[0].UserId, "Upcoming Addis to Debre Berhan Trip", "Your bus Selam Sky Coach 01 (ET-AA-3011) departs in a few hours. Keep Ticket TKT-DEMO-1001 ready.", "TripReminder", scheduledTrips[0].TripId, ct);
        await EnsureNotificationAsync(passengers[1].UserId, "Payment Confirmed via Telebirr", "ETB 260.00 payment received for Seat 2. Ticket TKT-DEMO-1002 is active.", "PaymentConfirmed", scheduledTrips[0].TripId, ct);
        await EnsureNotificationAsync(driverUsers[0].UserId, "New Scheduled Departure Assigned", "You are assigned to Addis Ababa - Debre Berhan Express on Selam Sky Coach 01.", "TripAssignment", scheduledTrips[0].TripId, ct);
        await EnsureNotificationAsync(driverUsers[1].UserId, "Trip Status Marked Delayed", "Debre Berhan - Addis Ababa Express has a delay notice recorded.", "TripDelay", delayedTrip.TripId, ct);

        await EnsureFeedbackAsync(passengers[0].UserId, driverUsers[0].UserId, "Driver", "Passenger", scheduledTrips[0].TripId, 5, "Smooth & Punctual Ride", "Clean luxury coach and very polite driver.", ct);
        await EnsureFeedbackAsync(passengers[2].UserId, admin.UserId, "Admin", "Passenger", scheduledTrips[1].TripId, 4, "Easy Mobile Booking", "Seat picker and ticket QR worked quickly.", ct);
        await EnsureFeedbackAsync(driverUsers[0].UserId, admin.UserId, "Admin", "Driver", scheduledTrips[0].TripId, 5, "Station Lineup Running Well", "Gate boarding queue at Autobus Tera was well organized.", ct);
    }

    private async Task<Trip> EnsureTripWithSeatsAsync(long routeId, long busId, Guid driverId, Guid createdBy, int capacity, DateTime depUtc, DateTime arrUtc, string status, CancellationToken ct)
    {
        var existing = await context.Trips
            .Include(t => t.TripSeats)
            .FirstOrDefaultAsync(t => t.RouteId == routeId && t.BusId == busId && t.TripStatus == status && t.DepartureTime >= depUtc.AddHours(-2) && t.DepartureTime <= depUtc.AddHours(2), ct);
        if (existing is not null) return existing;

        var trip = new Trip
        {
            RouteId = routeId,
            BusId = busId,
            DriverId = driverId,
            CreatedBy = createdBy,
            DepartureTime = depUtc,
            ExpectedArrival = arrUtc,
            ActualDeparture = status == "Completed" ? depUtc : null,
            ActualArrival = status == "Completed" ? arrUtc : null,
            TripStatus = status,
            CreatedAt = DateTime.UtcNow
        };
        context.Trips.Add(trip);
        await context.SaveChangesAsync(ct);

        for (var seat = 1; seat <= capacity; seat++)
        {
            context.TripSeats.Add(new TripSeat
            {
                TripId = trip.TripId,
                SeatNumber = seat.ToString(),
                SeatStatus = "Available"
            });
        }
        await context.SaveChangesAsync(ct);
        return trip;
    }

    private async Task EnsureBookedTicketAsync(string bookingRef, string ticketNum, string txRef, Trip trip, Guid passengerId, Guid? issuedByUserId, int seatNum, decimal fare, string provider, string paymentStatus, string ticketStatus, CancellationToken ct)
    {
        if (await context.Bookings.AnyAsync(b => b.BookingReference == bookingRef, ct)) return;

        var tripSeat = await context.TripSeats.FirstOrDefaultAsync(ts => ts.TripId == trip.TripId && ts.SeatNumber == seatNum.ToString(), ct);
        if (tripSeat is null || tripSeat.SeatStatus != "Available") return;

        var booking = new Booking
        {
            BookingReference = bookingRef,
            PassengerId = passengerId,
            TripId = trip.TripId,
            BookingStatus = ticketStatus == "Cancelled" ? "Cancelled" : "Confirmed",
            TotalAmount = fare,
            BookedAt = DateTime.UtcNow.AddHours(-2)
        };
        context.Bookings.Add(booking);
        await context.SaveChangesAsync(ct);

        if (ticketStatus != "Cancelled") tripSeat.SeatStatus = "Booked";

        var bookingSeat = new BookingSeat
        {
            BookingId = booking.BookingId,
            TripSeatId = tripSeat.TripSeatId,
            SeatPrice = fare,
            BookingSeatStatus = ticketStatus == "Cancelled" ? "Cancelled" : "Confirmed",
            CreatedAt = DateTime.UtcNow.AddHours(-2)
        };
        context.BookingSeats.Add(bookingSeat);
        await context.SaveChangesAsync(ct);

        context.Tickets.Add(new Ticket
        {
            BookingSeatId = bookingSeat.BookingSeatId,
            TicketNumber = ticketNum,
            QrCodeToken = Guid.NewGuid(),
            TicketStatus = ticketStatus,
            IssuedAt = DateTime.UtcNow.AddHours(-2),
            UsedAt = ticketStatus == "Used" ? DateTime.UtcNow.AddHours(-1) : null,
            IssuedByUserId = issuedByUserId
        });

        context.Payments.Add(new Payment
        {
            BookingId = booking.BookingId,
            PaymentProvider = provider,
            TransactionReference = txRef,
            Amount = fare,
            Currency = "ETB",
            PaymentStatus = paymentStatus,
            PaidAt = DateTime.UtcNow.AddHours(-2),
            CreatedAt = DateTime.UtcNow.AddHours(-2),
            RecordedByUserId = issuedByUserId
        });

        await context.SaveChangesAsync(ct);
    }

    private async Task EnsurePendingPaymentBookingAsync(string bookingRef, string txRef, Trip trip, Guid passengerId, int seatNum, decimal fare, string provider, string paymentStatus, CancellationToken ct)
    {
        if (await context.Bookings.AnyAsync(b => b.BookingReference == bookingRef, ct)) return;

        var tripSeat = await context.TripSeats.FirstOrDefaultAsync(ts => ts.TripId == trip.TripId && ts.SeatNumber == seatNum.ToString(), ct);
        if (tripSeat is null || tripSeat.SeatStatus != "Available") return;

        var booking = new Booking
        {
            BookingReference = bookingRef,
            PassengerId = passengerId,
            TripId = trip.TripId,
            BookingStatus = paymentStatus == "Failed" ? "Cancelled" : "AwaitingPayment",
            TotalAmount = fare,
            BookedAt = DateTime.UtcNow.AddMinutes(-20)
        };
        context.Bookings.Add(booking);
        await context.SaveChangesAsync(ct);

        context.BookingSeats.Add(new BookingSeat
        {
            BookingId = booking.BookingId,
            TripSeatId = tripSeat.TripSeatId,
            SeatPrice = fare,
            BookingSeatStatus = paymentStatus == "Failed" ? "Cancelled" : "Reserved",
            CreatedAt = DateTime.UtcNow.AddMinutes(-20)
        });

        if (paymentStatus == "Pending")
        {
            tripSeat.SeatStatus = "Held";
            tripSeat.HoldExpiresAt = DateTime.UtcNow.AddMinutes(10);
        }

        context.Payments.Add(new Payment
        {
            BookingId = booking.BookingId,
            PaymentProvider = provider,
            TransactionReference = txRef,
            Amount = fare,
            Currency = "ETB",
            PaymentStatus = paymentStatus,
            PaidAt = null,
            CreatedAt = DateTime.UtcNow.AddMinutes(-20)
        });

        await context.SaveChangesAsync(ct);
    }

    private async Task EnsureNotificationAsync(Guid userId, string title, string message, string type, long? tripId, CancellationToken ct)
    {
        if (await context.Notifications.AnyAsync(n => n.UserId == userId && n.Title == title, ct)) return;
        context.Notifications.Add(new Notification
        {
            UserId = userId,
            Title = title,
            Message = message,
            NotificationType = type,
            IsRead = false,
            RelatedTripId = tripId,
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync(ct);
    }

    private async Task EnsureFeedbackAsync(Guid senderId, Guid recipientId, string recipientRole, string senderRole, long? tripId, short rating, string subject, string comment, CancellationToken ct)
    {
        if (await context.Feedbacks.AnyAsync(f => f.UserId == senderId && f.Subject == subject, ct)) return;
        context.Feedbacks.Add(new Feedback
        {
            UserId = senderId,
            RecipientUserId = recipientId,
            RecipientRole = recipientRole,
            SenderRole = senderRole,
            TripId = tripId,
            Rating = rating,
            Subject = subject,
            Comment = comment,
            CreatedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync(ct);
    }
}
