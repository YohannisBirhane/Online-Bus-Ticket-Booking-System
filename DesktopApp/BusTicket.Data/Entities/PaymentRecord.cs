using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BusTicket.Data.Entities;

public class PaymentRecord
{
    public int Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string ReceiptNumber { get; set; } = string.Empty;

    [MaxLength(20)]
    public string BookingId { get; set; } = string.Empty;

    [MaxLength(20)]
    public string TicketId { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string PassengerName { get; set; } = string.Empty;

    [Required]
    [MaxLength(120)]
    public string RouteName { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    [Required]
    [MaxLength(30)]
    public string PaymentMethod { get; set; } = "Cash";

    [Required]
    [MaxLength(30)]
    public string PaymentStatus { get; set; } = "Paid";

    public DateTime TransactionDate { get; set; } = DateTime.UtcNow;

    [Required]
    [MaxLength(100)]
    public string CashierName { get; set; } = string.Empty;

    [MaxLength(300)]
    public string Notes { get; set; } = string.Empty;
}
