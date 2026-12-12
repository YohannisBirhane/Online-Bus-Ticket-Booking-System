using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BusTicket.Data.Entities;

public class TripSchedule
{
    public int Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string TripCode { get; set; } = string.Empty;

    public int RouteId { get; set; }
    public Route Route { get; set; } = null!;

    public int BusId { get; set; }
    public Bus Bus { get; set; } = null!;

    public int? DriverId { get; set; }
    public User? Driver { get; set; }

    public DateTime DepartureDate { get; set; }

    [Required]
    [MaxLength(20)]
    public string DepartureTime { get; set; } = "06:00 AM";

    [MaxLength(20)]
    public string EstimatedArrival { get; set; } = "02:30 PM";

    [MaxLength(30)]
    public string GateNumber { get; set; } = "Gate 01";

    [Range(1, 100)]
    public int TotalSeats { get; set; } = 51;

    public int BookedSeats { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Fare { get; set; }

    [Required]
    [MaxLength(30)]
    public string Status { get; set; } = "Scheduled";

    [MaxLength(300)]
    public string Notes { get; set; } = string.Empty;

    // Navigation property (One-to-Many)
    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
    public ICollection<BookingSeat> BookingSeats { get; set; } = new List<BookingSeat>();
}
