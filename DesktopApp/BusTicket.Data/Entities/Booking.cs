using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BusTicket.Data.Entities;

public class Booking
{
    public int Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string BookingCode { get; set; } = string.Empty;

    public int TripScheduleId { get; set; }
    public TripSchedule TripSchedule { get; set; } = null!;

    public int? PassengerUserId { get; set; }
    public User? PassengerUser { get; set; }

    [Required]
    [MaxLength(100)]
    public string PassengerName { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string PassengerPhone { get; set; } = string.Empty;

    [MaxLength(120)]
    public string PassengerEmail { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal FarePerSeat { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal AmountPaid { get; set; }

    [Required]
    [MaxLength(30)]
    public string BookingStatus { get; set; } = "Confirmed";

    [Required]
    [MaxLength(30)]
    public string PaymentStatus { get; set; } = "Paid";

    public DateTime BookingDate { get; set; } = DateTime.UtcNow;

    [MaxLength(300)]
    public string Notes { get; set; } = string.Empty;

    // Navigation property (One-to-Many)
    public ICollection<Ticket> Tickets { get; set; } = new List<Ticket>();
    public ICollection<BookingSeat> Seats { get; set; } = new List<BookingSeat>();
}
