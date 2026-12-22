using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index("UserId", "IsRead", "CreatedAt", Name = "IX_Notifications_User")]
public partial class Notification
{
    [Key]
    [Column("notification_id")]
    public long NotificationId { get; set; }

    [Column("user_id")]
    public Guid UserId { get; set; }

    [Column("title")]
    [StringLength(100)]
    public string Title { get; set; } = null!;

    [Column("message")]
    public string Message { get; set; } = null!;

    [Column("notification_type")]
    [StringLength(30)]
    [Unicode(false)]
    public string NotificationType { get; set; } = null!;

    [Column("is_read")]
    public bool IsRead { get; set; }

    [Column("related_trip_id")]
    public long? RelatedTripId { get; set; }

    [Column("created_at")]
    [Precision(0)]
    public DateTime CreatedAt { get; set; }

    [ForeignKey("UserId")]
    [InverseProperty("Notifications")]
    public virtual User User { get; set; } = null!;
}
