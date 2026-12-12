using System;
using System.Collections.Generic;
using System.Linq;
using Bus_Ticket_mgmt.Models;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Data
{
    public static class BusStore
    {
        public static List<Bus> GetAll() =>
            (ApiStoreRuntime.Wait(ApiStoreRuntime.Client.GetBusesAsync()) ?? new List<ApiBusDto>())
            .Select(Map).ToList();

        public static Bus? GetById(string id) =>
            GetAll().FirstOrDefault(bus => bus.BusId.Equals(id, StringComparison.OrdinalIgnoreCase));

        public static void Add(Bus bus)
        {
            var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.CreateBusAsync(ToDto(bus)));
            if (saved == null) throw new InvalidOperationException("The API returned no created bus.");
            bus.BusId = saved.BusCode;
        }

        public static bool Update(Bus bus)
        {
            var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.UpdateBusAsync(bus.BusId, ToDto(bus)));
            return saved != null;
        }

        public static bool Delete(string id)
        {
            ApiStoreRuntime.Wait(ApiStoreRuntime.Client.DeleteBusAsync(id));
            return true;
        }

        public static bool SetStatus(string id, string status)
        {
            var bus = GetById(id);
            if (bus == null) return false;
            bus.Status = status;
            if (status is "Maintenance" or "Inactive") bus.AssignedTrip = "None / Unavailable";
            return Update(bus);
        }

        public static bool IsPlateUnique(string plate, string? excludeBusId = null) =>
            !GetAll().Any(bus =>
                bus.PlateNumber.Equals(plate.Trim(), StringComparison.OrdinalIgnoreCase) &&
                (string.IsNullOrEmpty(excludeBusId) ||
                 !bus.BusId.Equals(excludeBusId, StringComparison.OrdinalIgnoreCase)));

        public static string GenerateNextId() => GenerateCode(GetAll().Select(bus => bus.BusId), "BUS", 3);
        public static int GetTotalCount() => GetAll().Count;
        public static int GetActiveCount() => GetAll().Count(bus => bus.Status == "Active");
        public static int GetMaintenanceCount() => GetAll().Count(bus => bus.Status == "Maintenance");
        public static int GetInactiveCount() => GetAll().Count(bus => bus.Status == "Inactive");

        private static Bus Map(ApiBusDto dto) => new(
            dto.BusCode, dto.PlateNumber, dto.Manufacturer, dto.Model, dto.BusType,
            dto.Capacity, dto.RegistrationDate, dto.RegistrationInfo, dto.Status,
            dto.AssignedTrip, dto.Notes, dto.DriverEmail);

        private static ApiBusDto ToDto(Bus bus) => new()
        {
            BusCode = bus.BusId,
            PlateNumber = bus.PlateNumber,
            Manufacturer = bus.Manufacturer,
            Model = bus.Model,
            BusType = bus.BusType,
            DriverEmail = bus.DriverEmail,
            Capacity = bus.Capacity,
            RegistrationDate = bus.RegistrationDate,
            RegistrationInfo = bus.RegistrationInfo,
            Status = bus.Status,
            AssignedTrip = bus.AssignedTrip,
            Notes = bus.Notes
        };

        internal static string GenerateCode(IEnumerable<string> codes, string prefix, int width = 0)
        {
            int max = codes.Where(code => code.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                .Select(code => int.TryParse(code.Substring(prefix.Length), out int number) ? number : 0)
                .DefaultIfEmpty(0)
                .Max();
            string suffix = (max + 1).ToString(width > 0 ? $"D{width}" : "0");
            return prefix + suffix;
        }
    }
}
