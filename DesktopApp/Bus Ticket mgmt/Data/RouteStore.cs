using System;
using System.Collections.Generic;
using System.Linq;
using Bus_Ticket_mgmt.Models;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Data
{
    public static class RouteStore
    {
        public static List<Route> GetAll() =>
            (ApiStoreRuntime.Wait(ApiStoreRuntime.Client.GetRoutesAsync()) ?? new List<ApiRouteDto>())
            .Select(Map).ToList();

        public static Route? GetById(string id) =>
            GetAll().FirstOrDefault(route => route.RouteId.Equals(id, StringComparison.OrdinalIgnoreCase));

        public static void Add(Route route)
        {
            var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.CreateRouteAsync(ToDto(route)));
            if (saved == null) throw new InvalidOperationException("The API returned no created route.");
            route.RouteId = saved.RouteCode;
        }

        public static bool Update(Route route) =>
            ApiStoreRuntime.Wait(ApiStoreRuntime.Client.UpdateRouteAsync(route.RouteId, ToDto(route))) != null;

        public static bool Delete(string id)
        {
            ApiStoreRuntime.Wait(ApiStoreRuntime.Client.DeleteRouteAsync(id));
            return true;
        }

        public static bool SetStatus(string id, string status)
        {
            var route = GetById(id);
            if (route == null) return false;
            route.Status = status;
            return Update(route);
        }

        public static bool ToggleStatus(string id)
        {
            var route = GetById(id);
            return route != null && SetStatus(id, route.Status == "Active" ? "Inactive" : "Active");
        }

        public static bool IsRouteIdUnique(string id, string? excludeId = null) =>
            !GetAll().Any(route =>
                route.RouteId.Equals(id.Trim(), StringComparison.OrdinalIgnoreCase) &&
                (string.IsNullOrEmpty(excludeId) ||
                 !route.RouteId.Equals(excludeId, StringComparison.OrdinalIgnoreCase)));

        public static string GenerateNextId() => BusStore.GenerateCode(GetAll().Select(route => route.RouteId), "RT", 3);
        public static int GetTotalCount() => GetAll().Count;
        public static int GetActiveCount() => GetAll().Count(route => route.Status == "Active");
        public static int GetInactiveCount() => GetAll().Count(route => route.Status == "Inactive");
        public static int GetTotalDistanceKm() => GetAll().Sum(route => route.DistanceKm);

        private static Route Map(ApiRouteDto dto) => new(
            dto.RouteCode, dto.RouteName, dto.Source, dto.Destination, dto.DistanceKm,
            dto.EstimatedTime, dto.BaseFare, dto.IntermediateStops, dto.Status, dto.Description)
        {
            CreatedDate = dto.CreatedAt
        };

        private static ApiRouteDto ToDto(Route route) => new()
        {
            RouteCode = route.RouteId,
            RouteName = route.RouteName,
            Source = route.Source,
            Destination = route.Destination,
            DistanceKm = route.DistanceKm,
            EstimatedTime = route.EstimatedTime,
            BaseFare = route.BaseFare,
            IntermediateStops = route.IntermediateStops,
            Status = route.Status,
            Description = route.Description,
            CreatedAt = route.CreatedDate
        };
    }
}
