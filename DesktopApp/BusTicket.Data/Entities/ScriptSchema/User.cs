using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index("Email", Name = "UQ_Users_Email", IsUnique = true)]
public partial class User
{
    [Key]
    [Column("user_id")]
    public Guid UserId { get; set; }

    [Column("role_id")]
    public short RoleId { get; set; }

    [Column("full_name")]
    [StringLength(100)]
    public string FullName { get; set; } = null!;

    [Column("username")]
    [StringLength(254)]
    [Unicode(false)]
    public string Username { get; set; } = null!;

    [Column("email")]
    [StringLength(254)]
    [Unicode(false)]
    public string Email { get; set; } = null!;

    [Column("password_hash")]
    [StringLength(255)]
    public string PasswordHash { get; set; } = null!;

    [Column("phone_number")]
    [StringLength(20)]
    [Unicode(false)]
    public string PhoneNumber { get; set; } = null!;

    [Column("profile_image")]
    [StringLength(500)]
    public string? ProfileImage { get; set; }

    [Column("account_status")]
    [StringLength(20)]
    [Unicode(false)]
    public string AccountStatus { get; set; } = null!;

    [Column("created_at")]
    [Precision(0)]
    public DateTime CreatedAt { get; set; }

    [Column("updated_at")]
    [Precision(0)]
    public DateTime? UpdatedAt { get; set; }

    [InverseProperty("Passenger")]
    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();

    [InverseProperty("User")]
    public virtual Driver? Driver { get; set; }

    [InverseProperty("User")]
    public virtual ICollection<Feedback> Feedbacks { get; set; } = new List<Feedback>();

    [InverseProperty("RecipientUser")]
    public virtual ICollection<Feedback> ReceivedFeedbacks { get; set; } = new List<Feedback>();

    [InverseProperty("User")]
    public virtual ICollection<Notification> Notifications { get; set; } = new List<Notification>();

    [InverseProperty("User")]
    public virtual ICollection<PasswordResetToken> PasswordResetTokens { get; set; } = new List<PasswordResetToken>();

    [ForeignKey("RoleId")]
    [InverseProperty("Users")]
    public virtual Role Role { get; set; } = null!;

    [InverseProperty("IssuedByUser")]
    public virtual ICollection<Ticket> IssuedTickets { get; set; } = new List<Ticket>();

    [InverseProperty("RecordedByUser")]
    public virtual ICollection<Payment> RecordedPayments { get; set; } = new List<Payment>();

    [InverseProperty("ScannedByNavigation")]
    public virtual ICollection<TicketScan> TicketScans { get; set; } = new List<TicketScan>();

    [InverseProperty("CreatedByNavigation")]
    public virtual ICollection<Trip> Trips { get; set; } = new List<Trip>();
}
