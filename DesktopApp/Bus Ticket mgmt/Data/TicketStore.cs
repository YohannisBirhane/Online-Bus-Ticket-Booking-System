using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using Bus_Ticket_mgmt.Models;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Data
{
    public static class TicketStore
    {
        public static List<Ticket> GetAll() =>
            (ApiStoreRuntime.Wait(ApiStoreRuntime.Client.GetTicketsAsync()) ?? new List<ApiTicketDto>())
            .Select(Map).ToList();

        public static Ticket? GetById(string id) =>
            GetAll().FirstOrDefault(ticket => ticket.TicketId.Equals(id, StringComparison.OrdinalIgnoreCase));

        public static bool Add(Ticket ticket)
        {
            var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.CreateTicketAsync(ToDto(ticket)));
            if (saved == null) throw new InvalidOperationException("The API returned no created ticket.");
            ticket.TicketId = saved.TicketCode;
            ticket.SecurityVerificationCode = saved.SecurityVerificationCode;
            return true;
        }

        public static bool Update(Ticket ticket) =>
            ApiStoreRuntime.Wait(ApiStoreRuntime.Client.UpdateTicketAsync(ticket.TicketId, ToDto(ticket))) != null;

        public static bool Cancel(string id) =>
            ApiStoreRuntime.Wait(ApiStoreRuntime.Client.CancelTicketAsync(id)) != null;

        public static List<Ticket> GetByBookingId(string bookingId) =>
            GetAll().Where(ticket =>
                ticket.BookingId.Equals(bookingId, StringComparison.OrdinalIgnoreCase)).ToList();

        public static int GetTodayBoardingCount() =>
            GetAll().Count(ticket => ticket.Status == "Boarded" &&
                                     ticket.BoardedTime?.Date == DateTime.Today);

        public static bool CancelTicket(string id, out string message)
        {
            try
            {
                var updated = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.CancelTicketAsync(id));
                message = updated == null ? "The API returned no updated ticket." : "Ticket cancelled.";
                return updated != null;
            }
            catch (HttpRequestException ex)
            {
                message = ex.Message;
                return false;
            }
        }

        public static bool Delete(string id)
        {
            ApiStoreRuntime.Wait(ApiStoreRuntime.Client.DeleteTicketAsync(id));
            return true;
        }

        public static bool VerifyAndBoard(string identifier, string officerName, out string message, out Ticket? ticket)
        {
            try
            {
                var result = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.VerifyTicketAsync(new ApiVerifyTicketDto
                {
                    Identifier = identifier,
                    OfficerName = officerName
                }));
                ticket = result == null ? null : Map(result);
                message = ticket == null ? "The API returned no verified ticket." : "Ticket verified and passenger boarded.";
                return ticket != null;
            }
            catch (HttpRequestException ex)
            {
                ticket = null;
                message = ex.Message;
                return false;
            }
        }

        public static string GenerateNextId() =>
            "TK" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();

        public static int GetTotalCount() => GetAll().Count;
        public static int GetValidCount() => GetAll().Count(ticket => ticket.Status == "Valid");
        public static int GetBoardedCount() => GetAll().Count(ticket => ticket.Status == "Boarded");
        public static int GetCancelledCount() => GetAll().Count(ticket => ticket.Status == "Cancelled");
        public static int GetTodayIssuedCount() =>
            GetAll().Count(ticket => ticket.IssuedDate.Date == DateTime.Today);

        private static Ticket Map(ApiTicketDto dto) => new()
        {
            TicketId = dto.TicketCode,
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
            GateNumber = dto.GateNumber,
            AssignedBusPlate = dto.BusPlateNumber,
            BusModel = dto.BusModel,
            SeatNumber = dto.SeatNumber,
            FareAmount = dto.FareAmount,
            Status = dto.Status,
            SecurityVerificationCode = dto.SecurityVerificationCode,
            IssuedDate = dto.IssuedDate.Kind == DateTimeKind.Utc ? dto.IssuedDate.ToLocalTime() : dto.IssuedDate,
            BoardedTime = dto.BoardedTime.HasValue
                ? (dto.BoardedTime.Value.Kind == DateTimeKind.Utc ? dto.BoardedTime.Value.ToLocalTime() : dto.BoardedTime.Value)
                : null,
            VerifiedBy = dto.VerifiedBy,
            PaymentStatus = dto.PaymentStatus,
            IssuedByOfficer = dto.IssuedByOfficer,
            LuggageAllowance = dto.LuggageAllowance,
            Notes = dto.Notes
        };

        private static ApiTicketDto ToDto(Ticket ticket) => new()
        {
            TicketCode = ticket.TicketId,
            BookingCode = ticket.BookingId,
            PassengerName = ticket.PassengerName,
            PassengerPhone = ticket.PassengerPhone,
            PassengerEmail = ticket.PassengerEmail,
            RouteCode = ticket.RouteId,
            RouteName = ticket.RouteName,
            Source = ticket.Source,
            Destination = ticket.Destination,
            TravelDate = ticket.TravelDate,
            DepartureTime = ticket.DepartureTime,
            GateNumber = ticket.GateNumber,
            BusPlateNumber = ticket.AssignedBusPlate,
            BusModel = ticket.BusModel,
            SeatNumber = ticket.SeatNumber,
            FareAmount = ticket.FareAmount,
            Status = ticket.Status,
            SecurityVerificationCode = ticket.SecurityVerificationCode,
            IssuedDate = ticket.IssuedDate,
            BoardedTime = ticket.BoardedTime,
            VerifiedBy = ticket.VerifiedBy,
            LuggageAllowance = ticket.LuggageAllowance,
            Notes = ticket.Notes
        };
    }
}
