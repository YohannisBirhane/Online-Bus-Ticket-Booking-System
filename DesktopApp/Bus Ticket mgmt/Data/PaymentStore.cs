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
            BusStore.GenerateCode(GetAll().Select(record => record.ReceiptNumber), "REC-", 0);

        public static decimal GetTotalCollectionsToday() =>
            GetAll().Where(IsToday).Where(record => record.PaymentStatus == "Paid").Sum(record => record.Amount);

        public static decimal GetCashTotalToday() =>
            GetAll().Where(IsToday).Where(record =>
                record.PaymentStatus == "Paid" &&
                record.PaymentMethod.Equals("Cash", StringComparison.OrdinalIgnoreCase)).Sum(record => record.Amount);

        public static decimal GetDigitalTotalToday() =>
            GetAll().Where(IsToday).Where(record =>
                record.PaymentStatus == "Paid" &&
                !record.PaymentMethod.Equals("Cash", StringComparison.OrdinalIgnoreCase)).Sum(record => record.Amount);

        public static decimal GetRefundsTotalToday() =>
            GetAll().Where(IsToday).Where(record => record.PaymentStatus == "Refunded").Sum(record => record.Amount);

        private static bool IsToday(PaymentRecord record) =>
            record.TransactionDate.Date == DateTime.Today;

        private static PaymentRecord Map(ApiPaymentDto dto) => new(
            dto.ReceiptNumber, dto.BookingCode, dto.TicketCode, dto.PassengerName,
            dto.RouteName, dto.Amount, dto.PaymentMethod, dto.PaymentStatus,
            dto.TransactionDate, dto.CashierName, dto.Notes);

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
