using System.ComponentModel.DataAnnotations;

namespace BusTicket.Data.Entities;

public class Bus
{
    public int Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string BusCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string PlateNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(60)]
    public string Manufacturer { get; set; } = string.Empty;

    [Required]
    [MaxLength(60)]
    public string Model { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string BusType { get; set; } = "Luxury";

    [Range(1, 100)]
    public int Capacity { get; set; } = 51;

    [Required]
    [MaxLength(30)]
    public string Status { get; set; } = "Active";

    public DateTime RegistrationDate { get; set; } = DateTime.UtcNow;

    [MaxLength(300)]
    public string Notes { get; set; } = string.Empty;

    [MaxLength(40)]
    public string RegistrationInfo { get; set; } = string.Empty;

    // Navigation property (One-to-Many)
    public ICollection<TripSchedule> TripSchedules { get; set; } = new List<TripSchedule>();
}
