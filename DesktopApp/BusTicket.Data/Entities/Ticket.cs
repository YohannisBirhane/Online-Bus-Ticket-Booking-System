using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BusTicket.Data.Entities;

public class Ticket
{
    public int Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string TicketCode { get; set; } = string.Empty;

    public int BookingId { get; set; }
    public Booking Booking { get; set; } = null!;

    [Range(1, 100)]
    public int SeatNumber { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal FareAmount { get; set; }

    [Required]
    [MaxLength(50)]
    public string SecurityVerificationCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "Valid";

    public DateTime IssuedDate { get; set; } = DateTime.UtcNow;
    public DateTime? BoardedTime { get; set; }

    [MaxLength(100)]
    public string VerifiedBy { get; set; } = string.Empty;

    [MaxLength(100)]
    public string LuggageAllowance { get; set; } = "25 kg (1 Piece Cargo + 1 Handbag)";

    [MaxLength(300)]
    public string Notes { get; set; } = string.Empty;
}
