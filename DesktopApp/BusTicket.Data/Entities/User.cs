using System.ComponentModel.DataAnnotations;

namespace BusTicket.Data.Entities;

public class User
{
    public int Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string UserCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 3)]
    public string Username { get; set; } = string.Empty;

    [Required]
    [MaxLength(120)]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [MaxLength(30)]
    public string Phone { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Address { get; set; } = string.Empty;

    [Required]
    public string PasswordHash { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string Role { get; set; } = UserRoles.Passenger;

    [Required]
    [MaxLength(20)]
    public string Status { get; set; } = "Active";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties (One-to-Many)
    public ICollection<TripSchedule> DrivenTrips { get; set; } = new List<TripSchedule>();
    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}
