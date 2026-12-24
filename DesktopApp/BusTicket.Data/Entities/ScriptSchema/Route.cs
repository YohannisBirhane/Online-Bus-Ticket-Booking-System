using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

public partial class Route
{
    [Key]
    [Column("route_id")]
    public long RouteId { get; set; }

    [Column("route_name")]
    [StringLength(100)]
    public string RouteName { get; set; } = null!;

    [Column("origin")]
    [StringLength(100)]
    public string Origin { get; set; } = null!;

    [Column("destination")]
    [StringLength(100)]
    public string Destination { get; set; } = null!;

    [Column("distance_km", TypeName = "decimal(10, 2)")]
    public decimal? DistanceKm { get; set; }

    [Column("estimated_duration_minutes")]
    public int? EstimatedDurationMinutes { get; set; }

    [Column("description")]
    public string? Description { get; set; }

    [Column("created_at")]
    [Precision(0)]
    public DateTime CreatedAt { get; set; }

    [InverseProperty("Route")]
    public virtual ICollection<DriverAssignment> DriverAssignments { get; set; } = new List<DriverAssignment>();

    [InverseProperty("Route")]
    public virtual ICollection<DriverLineup> DriverLineups { get; set; } = new List<DriverLineup>();

    [InverseProperty("Route")]
    public virtual ICollection<Trip> Trips { get; set; } = new List<Trip>();
}
