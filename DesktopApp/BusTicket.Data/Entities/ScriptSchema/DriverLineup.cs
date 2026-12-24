using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

public partial class DriverLineup
{
    [Key]
    [Column("lineup_id")]
    public long LineupId { get; set; }

    [Column("route_id")]
    public long RouteId { get; set; }

    [Column("driver_id")]
    public Guid DriverId { get; set; }

    [Column("queue_position")]
    public int QueuePosition { get; set; }

    [Column("status")]
    [StringLength(20)]
    [Unicode(false)]
    public string Status { get; set; } = null!;

    [Column("entered_at")]
    [Precision(0)]
    public DateTime EnteredAt { get; set; }

    [Column("promoted_at")]
    [Precision(0)]
    public DateTime? PromotedAt { get; set; }

    [Column("completed_at")]
    [Precision(0)]
    public DateTime? CompletedAt { get; set; }

    [ForeignKey("DriverId")]
    [InverseProperty("DriverLineups")]
    public virtual Driver Driver { get; set; } = null!;

    [ForeignKey("RouteId")]
    [InverseProperty("DriverLineups")]
    public virtual Route Route { get; set; } = null!;
}
