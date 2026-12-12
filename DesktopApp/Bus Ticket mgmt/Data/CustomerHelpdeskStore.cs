using System;
using System.Collections.Generic;
using System.Linq;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Data
{
    public sealed class CustomerInquiryRecord
    {
        public string InquiryCode { get; set; } = string.Empty;
        public string PassengerName { get; set; } = string.Empty;
        public string ContactPhone { get; set; } = string.Empty;
        public string Category { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending";
        public DateTime RecordedDate { get; set; } = DateTime.Now;
        public string AttendedBy { get; set; } = string.Empty;
        public string ResolutionNotes { get; set; } = string.Empty;
    }

    public static class CustomerHelpdeskStore
    {
        public static List<CustomerInquiryRecord> GetAll() =>
            (ApiStoreRuntime.Wait(ApiStoreRuntime.Client.GetInquiriesAsync()) ?? new List<ApiInquiryDto>())
            .Select(Map).ToList();

        public static CustomerInquiryRecord? GetById(string id) =>
            GetAll().FirstOrDefault(record =>
                record.InquiryCode.Equals(id, StringComparison.OrdinalIgnoreCase));

        public static void Add(CustomerInquiryRecord record)
        {
            var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.CreateInquiryAsync(ToDto(record)));
            if (saved == null) throw new InvalidOperationException("The API returned no created inquiry.");
            record.InquiryCode = saved.InquiryCode;
        }

        public static bool Resolve(string id, string resolution)
        {
            var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.ResolveInquiryAsync(id, resolution));
            return saved != null;
        }

        public static string GenerateNextId() =>
            BusStore.GenerateCode(GetAll().Select(record => record.InquiryCode), "INQ-", 0);

        private static CustomerInquiryRecord Map(ApiInquiryDto dto) => new()
        {
            InquiryCode = dto.InquiryCode,
            PassengerName = dto.PassengerName,
            ContactPhone = dto.ContactPhone,
            Category = dto.Category,
            Subject = dto.Subject,
            Details = dto.Details,
            Status = dto.Status,
            RecordedDate = dto.RecordedDate,
            AttendedBy = dto.AttendedBy,
            ResolutionNotes = dto.ResolutionNotes
        };

        private static ApiInquiryDto ToDto(CustomerInquiryRecord record) => new()
        {
            InquiryCode = record.InquiryCode,
            PassengerName = record.PassengerName,
            ContactPhone = record.ContactPhone,
            Category = record.Category,
            Subject = record.Subject,
            Details = record.Details,
            Status = record.Status,
            RecordedDate = record.RecordedDate,
            AttendedBy = record.AttendedBy,
            ResolutionNotes = record.ResolutionNotes
        };
    }
}
