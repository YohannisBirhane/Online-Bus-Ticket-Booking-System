using System;
using System.Collections.Generic;
using System.Linq;
using Bus_Ticket_mgmt.Services;

namespace Bus_Ticket_mgmt.Data
{
    public sealed class PaymentRecord
    {
        public string ReceiptNumber { get; set; } = string.Empty;
        public string BookingId { get; set; } = string.Empty;
        public string TicketId { get; set; } = string.Empty;
        public string PassengerName { get; set; } = string.Empty;
        public string RouteName { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string PaymentMethod { get; set; } = "Cash";
        public string PaymentStatus { get; set; } = "Paid";
        public DateTime TransactionDate { get; set; } = DateTime.Now;
        public string CashierName { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;

        public PaymentRecord() { }

        public PaymentRecord(string receiptNumber, string bookingId, string ticketId,
            string passengerName, string routeName, decimal amount, string paymentMethod,
            string paymentStatus, DateTime transactionDate, string cashierName, string notes)
        {
            ReceiptNumber = receiptNumber;
            BookingId = bookingId;
            TicketId = ticketId;
            PassengerName = passengerName;
            RouteName = routeName;
            Amount = amount;
            PaymentMethod = paymentMethod;
            PaymentStatus = paymentStatus;
            TransactionDate = transactionDate;
            CashierName = cashierName;
            Notes = notes;
        }
    }

    public sealed record PaymentSummary(
        decimal TotalRevenueCollected,
        decimal CashRevenue,
        decimal DigitalRevenue,
        decimal RefundedTotal,
        int TotalCount,
        int PaidCount,
        int PendingCount,
        int FailedCount,
        int RefundedCount,
        int CashCount,
        int DigitalCount);

    public static class PaymentStore
    {
        public static List<PaymentRecord> GetAll() =>
            (ApiStoreRuntime.Wait(ApiStoreRuntime.Client.GetPaymentsAsync()) ?? new List<ApiPaymentDto>())
            .Select(Map).ToList();

        public static PaymentRecord? GetByReceiptNumber(string receiptNumber) =>
            GetAll().FirstOrDefault(record =>
                record.ReceiptNumber.Equals(receiptNumber, StringComparison.OrdinalIgnoreCase));

        public static void Add(PaymentRecord record)
        {
            var saved = ApiStoreRuntime.Wait(ApiStoreRuntime.Client.CreatePaymentAsync(ToDto(record)));
            if (saved == null) throw new InvalidOperationException("The API returned no created payment.");
            record.ReceiptNumber = saved.ReceiptNumber;
        }

        public static PaymentRecord? Refund(string receiptNumber, string notes)
        {
            var saved = ApiStoreRuntime.Wait(
                ApiStoreRuntime.Client.RefundPaymentAsync(receiptNumber, notes));
            return saved == null ? null : Map(saved);
        }

        public static string GenerateNextReceiptNo() =>
            "REC-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();

        public static bool IsPaidStatus(string? status) =>
            NormalizeStatus(status).Equals("Paid", StringComparison.OrdinalIgnoreCase);

        public static bool IsPendingStatus(string? status) =>
            NormalizeStatus(status).Equals("Pending", StringComparison.OrdinalIgnoreCase);

        public static bool IsFailedStatus(string? status) =>
            NormalizeStatus(status).Equals("Failed", StringComparison.OrdinalIgnoreCase);

        public static bool IsRefundedStatus(string? status) =>
            NormalizeStatus(status).Equals("Refunded", StringComparison.OrdinalIgnoreCase);

        public static bool IsDigitalMethod(string? method) =>
            !string.IsNullOrWhiteSpace(method) &&
            !method.Trim().Equals("Cash", StringComparison.OrdinalIgnoreCase);

        public static string GetMethodCategory(string? method) =>
            IsDigitalMethod(method) ? "Digital" : "Cash";

        public static string NormalizeStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status)) return "Pending";
            return status.Trim().ToLowerInvariant() switch
            {
                "successful" or "paid" => "Paid",
                "initiated" or "pending" => "Pending",
                "failed" => "Failed",
                "refunded" => "Refunded",
                "cancelled" => "Cancelled",
                _ => status.Trim()
            };
        }

        /// <summary>
        /// Summarizes revenue from successful (Paid) payments only; refunded records carry status
        /// "Refunded" and are tracked separately so revenue is neither inflated nor double-subtracted.
        /// </summary>
        public static PaymentSummary Summarize(IEnumerable<PaymentRecord> records)
        {
            decimal totalRevenue = 0m;
            decimal cashRevenue = 0m;
            decimal digitalRevenue = 0m;
            decimal refundedTotal = 0m;
            int totalCount = 0;
            int paidCount = 0;
            int pendingCount = 0;
            int failedCount = 0;
            int refundedCount = 0;
            int cashCount = 0;
            int digitalCount = 0;

            foreach (var record in records)
            {
                totalCount++;
                bool isDigital = IsDigitalMethod(record.PaymentMethod);
                if (isDigital) digitalCount++;
                else cashCount++;

                if (IsPaidStatus(record.PaymentStatus))
                {
                    paidCount++;
                    totalRevenue += record.Amount;
                    if (isDigital) digitalRevenue += record.Amount;
                    else cashRevenue += record.Amount;
                }
                else if (IsPendingStatus(record.PaymentStatus))
                {
                    pendingCount++;
                }
                else if (IsFailedStatus(record.PaymentStatus))
                {
                    failedCount++;
                }
                else if (IsRefundedStatus(record.PaymentStatus))
                {
                    refundedCount++;
                    refundedTotal += record.Amount;
                }
            }

            return new PaymentSummary(
                totalRevenue,
                cashRevenue,
                digitalRevenue,
                refundedTotal,
                totalCount,
                paidCount,
                pendingCount,
                failedCount,
                refundedCount,
                cashCount,
                digitalCount);
        }

        public static decimal GetTotalCollectionsToday() =>
            GetAll().Where(IsToday).Where(record => IsPaidStatus(record.PaymentStatus)).Sum(record => record.Amount);

        public static decimal GetCashTotalToday() =>
            GetAll().Where(IsToday).Where(record =>
                IsPaidStatus(record.PaymentStatus) &&
                !IsDigitalMethod(record.PaymentMethod)).Sum(record => record.Amount);

        public static decimal GetDigitalTotalToday() =>
            GetAll().Where(IsToday).Where(record =>
                IsPaidStatus(record.PaymentStatus) &&
                IsDigitalMethod(record.PaymentMethod)).Sum(record => record.Amount);

        public static decimal GetRefundsTotalToday() =>
            GetAll().Where(IsToday).Where(record => IsRefundedStatus(record.PaymentStatus)).Sum(record => record.Amount);

        private static bool IsToday(PaymentRecord record) =>
            record.TransactionDate.Date == DateTime.Today;

        private static PaymentRecord Map(ApiPaymentDto dto) => new(
            dto.ReceiptNumber, dto.BookingCode, dto.TicketCode, dto.PassengerName,
            dto.RouteName, dto.Amount, dto.PaymentMethod,
            NormalizeStatus(dto.PaymentStatus),
            dto.TransactionDate.Kind == DateTimeKind.Utc
                ? dto.TransactionDate.ToLocalTime()
                : dto.TransactionDate,
            dto.CashierName, dto.Notes);

        private static ApiPaymentDto ToDto(PaymentRecord record) => new()
        {
            ReceiptNumber = record.ReceiptNumber,
            BookingCode = record.BookingId,
            TicketCode = record.TicketId,
            PassengerName = record.PassengerName,
            RouteName = record.RouteName,
            Amount = record.Amount,
            PaymentMethod = record.PaymentMethod,
            PaymentStatus = record.PaymentStatus,
            TransactionDate = record.TransactionDate,
            CashierName = record.CashierName,
            Notes = record.Notes
        };
    }
}
