using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using Bus_Ticket_mgmt.Models;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Data
{
    public static class TripScheduleStore
    {
        public static List<TripSchedule> GetAll() =>
            (ApiStoreRuntime.Wait(ApiStoreRuntime.Client.GetTripsAsync()) ?? new List<ApiTripDto>())
            .Select(Map).ToList();

        public static TripSchedule? GetById(string id) =>
            GetAll().FirstOrDefault(trip => trip.TripId.Equals(id, StringComparison.OrdinalIgnoreCase));

        public static bool Add(TripSchedule trip, out string error)
        {
            try
            {
                var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.CreateTripAsync(ToDto(trip)));
                if (saved != null) trip.TripId = saved.TripCode;
                error = string.Empty;
                return saved != null;
            }
            catch (HttpRequestException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool Update(TripSchedule trip, out string error)
        {
            try
            {
                var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.UpdateTripAsync(trip.TripId, ToDto(trip)));
                error = saved == null ? "The API returned no updated trip." : string.Empty;
                return saved != null;
            }
            catch (HttpRequestException ex)
            {
                error = ex.Message;
                return false;
            }
        }

        public static bool UpdateStatus(string id, string status)
        {
            var updated = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.UpdateTripStatusAsync(id, status));
            return updated != null;
        }

        public static bool Delete(string id)
        {
            ApiStoreRuntime.Wait(ApiStoreRuntime.Client.DeleteTripAsync(id));
            return true;
        }

        public static string GenerateNextId() =>
            BusStore.GenerateCode(GetAll().Select(trip => trip.TripId), "TRP-", 0);

        public static (int Total, int Scheduled, int Departed, int Delayed, int Completed) GetMetrics()
        {
            var trips = GetAll();
            return (
                trips.Count,
                trips.Count(trip => trip.Status is "Scheduled" or "Boarding"),
                trips.Count(trip => trip.Status is "Departed" or "On Route"),
                trips.Count(trip => trip.Status == "Delayed"),
                trips.Count(trip => trip.Status == "Completed"));
        }

        private static TripSchedule Map(ApiTripDto dto) => new(
            dto.TripCode,
            dto.RouteCode,
            dto.RouteName,
            dto.BusPlateNumber,
            dto.DriverName,
            dto.DepartureDate,
            dto.DepartureTime,
            dto.EstimatedArrival,
            dto.GateNumber,
            dto.TotalSeats,
            dto.BookedSeats,
            dto.Fare,
            dto.Status,
            dto.Notes);

        private static ApiTripDto ToDto(TripSchedule trip)
        {
            var route = RouteStore.GetById(trip.RouteId);
            var driverName = trip.DriverName.Trim();
            var driver = string.IsNullOrEmpty(driverName)
                ? null
                : UserStore.GetAll().FirstOrDefault(user =>
                    user.Role.Equals("Driver", StringComparison.OrdinalIgnoreCase) &&
                    user.Status.Equals("Active", StringComparison.OrdinalIgnoreCase) &&
                    (user.FullName.Equals(driverName, StringComparison.OrdinalIgnoreCase) ||
                     user.Username.Equals(driverName, StringComparison.OrdinalIgnoreCase)));
            if (!string.IsNullOrEmpty(driverName) && driver == null)
            {
                throw new InvalidOperationException("The selected driver is not an active account in the database.");
            }

            return new ApiTripDto
            {
                TripCode = trip.TripId,
                RouteCode = trip.RouteId,
                RouteName = route?.RouteName ?? trip.RouteName,
                Source = route?.Source ?? string.Empty,
                Destination = route?.Destination ?? string.Empty,
                BusPlateNumber = trip.BusPlate,
                DriverName = driver?.FullName ?? string.Empty,
                DriverUsername = driver?.Username,
                DepartureDate = trip.DepartureDate,
                DepartureTime = trip.DepartureTime,
                EstimatedArrival = trip.EstimatedArrival,
                GateNumber = trip.GateNumber,
                TotalSeats = trip.TotalSeats,
                BookedSeats = trip.BookedSeats,
                Fare = trip.Fare,
                Status = trip.Status,
                Notes = trip.Notes
            };
        }
    }
}
