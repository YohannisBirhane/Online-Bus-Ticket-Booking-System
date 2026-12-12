using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Table("Feedback")]
public partial class Feedback
{
    [Key]
    [Column("feedback_id")]
    public long FeedbackId { get; set; }

    [Column("user_id")]
    public Guid UserId { get; set; }

    [Column("trip_id")]
    public long TripId { get; set; }

    [Column("rating")]
    public short Rating { get; set; }

    [Column("comment")]
    public string? Comment { get; set; }

    [Column("created_at")]
    [Precision(0)]
    public DateTime CreatedAt { get; set; }

    [ForeignKey("TripId")]
    [InverseProperty("Feedbacks")]
    public virtual Trip Trip { get; set; } = null!;

    [ForeignKey("UserId")]
    [InverseProperty("Feedbacks")]
    public virtual User User { get; set; } = null!;
}
