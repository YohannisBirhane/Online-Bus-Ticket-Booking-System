using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BusTicket.Data.Entities;

public class Route
{
    public int Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string RouteCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(120)]
    public string RouteName { get; set; } = string.Empty;

    [Required]
    [MaxLength(80)]
    public string Source { get; set; } = string.Empty;

    [Required]
    [MaxLength(80)]
    public string Destination { get; set; } = string.Empty;

    [Range(1, 5000)]
    public int DistanceKm { get; set; }

    [MaxLength(40)]
    public string EstimatedTime { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal BaseFare { get; set; }

    [MaxLength(200)]
    public string IntermediateStops { get; set; } = string.Empty;

    [MaxLength(300)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "Active";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation property (One-to-Many)
    public ICollection<TripSchedule> TripSchedules { get; set; } = new List<TripSchedule>();
}
