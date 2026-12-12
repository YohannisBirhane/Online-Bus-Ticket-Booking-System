using System;
using System.Collections.Generic;
using System.Linq;
using Bus_Ticket_mgmt.Models;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Data
{
    public static class BookingStore
    {
        public static List<Booking> GetAll() =>
            (ApiStoreRuntime.Wait(ApiStoreRuntime.Client.GetBookingsAsync()) ?? new List<ApiBookingDto>())
            .Select(Map).ToList();

        public static Booking? GetById(string id) =>
            GetAll().FirstOrDefault(booking => booking.BookingId.Equals(id, StringComparison.OrdinalIgnoreCase));

        public static HashSet<int> GetBookedSeats(string tripCode, string? excludeBookingCode = null) =>
            ApiStoreRuntime.Wait(ApiStoreRuntime.Client.GetBookedSeatsAsync(tripCode, excludeBookingCode))
            ?? new HashSet<int>();

        public static void Add(Booking booking)
        {
            var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.CreateBookingAsync(ToDto(booking)));
            if (saved == null) throw new InvalidOperationException("The API returned no created booking.");
            booking.BookingId = saved.BookingCode;
        }

        public static bool Update(Booking booking)
        {
            var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.UpdateBookingAsync(booking.BookingId, ToDto(booking)));
            return saved != null;
        }

        public static bool Cancel(string id)
        {
            var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.CancelBookingAsync(id));
            return saved != null;
        }

        public static bool CancelBooking(string id) => Cancel(id);

        public static bool IsBookingReferenceUnique(string id, string? excludeBookingCode = null) =>
            !GetAll().Any(booking =>
                booking.BookingId.Equals(id.Trim(), StringComparison.OrdinalIgnoreCase) &&
                (string.IsNullOrEmpty(excludeBookingCode) ||
                 !booking.BookingId.Equals(excludeBookingCode, StringComparison.OrdinalIgnoreCase)));

        public static bool Delete(string id)
        {
            ApiStoreRuntime.Wait(ApiStoreRuntime.Client.DeleteBookingAsync(id));
            return true;
        }

        public static string GenerateNextId() =>
            BusStore.GenerateCode(GetAll().Select(booking => booking.BookingId), "BK", 4);

        public static int GetTotalCount() => GetAll().Count;
        public static int GetActiveCount() => GetAll().Count(booking => booking.BookingStatus != "Cancelled");
        public static int GetConfirmedCount() => GetAll().Count(booking => booking.BookingStatus == "Confirmed");
        public static int GetPendingCount() => GetAll().Count(booking => booking.BookingStatus == "Pending");
        public static int GetCancelledCount() => GetAll().Count(booking => booking.BookingStatus == "Cancelled");
        public static int GetTodayCount() => GetAll().Count(booking => booking.BookingDate.Date == DateTime.Today);
        public static decimal GetTotalRevenue() => GetAll().Where(booking => booking.PaymentStatus == "Paid").Sum(booking => booking.AmountPaid);

        private static Booking Map(ApiBookingDto dto) => new()
        {
            BookingId = dto.BookingCode,
            PassengerName = dto.PassengerName,
            PassengerPhone = dto.PassengerPhone,
            PassengerEmail = dto.PassengerEmail,
            RouteId = dto.RouteCode,
            RouteName = dto.RouteName,
            Source = dto.Source,
            Destination = dto.Destination,
            TravelDate = dto.TravelDate,
            DepartureTime = dto.DepartureTime,
            AssignedBus = dto.BusPlateNumber,
            Seats = dto.Seats ?? new List<int>(),
            FarePerSeat = dto.FarePerSeat,
            TotalAmount = dto.TotalAmount,
            AmountPaid = dto.AmountPaid,
            BookingStatus = dto.BookingStatus,
            PaymentStatus = dto.PaymentStatus,
            BookingDate = dto.BookingDate,
            Notes = dto.Notes
        };

        private static ApiBookingDto ToDto(Booking booking) => new()
        {
            BookingCode = booking.BookingId,
            PassengerName = booking.PassengerName,
            PassengerPhone = booking.PassengerPhone,
            PassengerEmail = booking.PassengerEmail,
            RouteCode = booking.RouteId,
            RouteName = booking.RouteName,
            TravelDate = booking.TravelDate,
            DepartureTime = booking.DepartureTime,
            BusPlateNumber = booking.AssignedBus,
            Seats = booking.Seats,
            FarePerSeat = booking.FarePerSeat,
            TotalAmount = booking.TotalAmount,
            AmountPaid = booking.AmountPaid,
            BookingStatus = booking.BookingStatus,
            PaymentStatus = booking.PaymentStatus,
            BookingDate = booking.BookingDate,
            Notes = booking.Notes
        };
    }
}
