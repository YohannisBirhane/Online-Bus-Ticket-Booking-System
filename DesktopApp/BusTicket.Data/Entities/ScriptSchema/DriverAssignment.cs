using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index("BusId", Name = "UQ_DriverAssignments_Bus", IsUnique = true)]
[Index("DriverId", Name = "UQ_DriverAssignments_Driver", IsUnique = true)]
[Index("DriverId", "BusId", "RouteId", Name = "UQ_DriverAssignments_DriverBusRoute", IsUnique = true)]
public partial class DriverAssignment
{
    [Key]
    [Column("assignment_id")]
    public long AssignmentId { get; set; }

    [Column("driver_id")]
    public Guid DriverId { get; set; }

    [Column("bus_id")]
    public long BusId { get; set; }

    [Column("route_id")]
    public long RouteId { get; set; }

    [Column("price_per_seat", TypeName = "decimal(10, 2)")]
    public decimal PricePerSeat { get; set; }

    [Column("assigned_at")]
    [Precision(0)]
    public DateTime AssignedAt { get; set; }

    [ForeignKey("BusId")]
    [InverseProperty("DriverAssignmentBus")]
    public virtual Bus Bus { get; set; } = null!;

    [ForeignKey("DriverId, BusId")]
    [InverseProperty("DriverAssignmentBusNavigations")]
    public virtual Bus BusNavigation { get; set; } = null!;

    [ForeignKey("DriverId")]
    [InverseProperty("DriverAssignment")]
    public virtual Driver Driver { get; set; } = null!;

    [ForeignKey("RouteId")]
    [InverseProperty("DriverAssignments")]
    public virtual Route Route { get; set; } = null!;

    [InverseProperty("DriverAssignment")]
    public virtual ICollection<Trip> Trips { get; set; } = new List<Trip>();
}
