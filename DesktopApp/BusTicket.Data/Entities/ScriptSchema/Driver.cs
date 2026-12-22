using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index("UserId", Name = "UQ_Drivers_User", IsUnique = true)]
public partial class Driver
{
    [Key]
    [Column("driver_id")]
    public Guid DriverId { get; set; }

    [Column("user_id")]
    public Guid UserId { get; set; }

    [Column("driver_status")]
    [StringLength(20)]
    [Unicode(false)]
    public string DriverStatus { get; set; } = null!;

    [Column("license_number")]
    [StringLength(50)]
    [Unicode(false)]
    public string? LicenseNumber { get; set; }

    [Column("license_category")]
    [StringLength(50)]
    [Unicode(false)]
    public string? LicenseCategory { get; set; }

    [Column("assigned_at")]
    [Precision(0)]
    public DateTime? AssignedAt { get; set; }

    [InverseProperty("Driver")]
    public virtual Bus? Bus { get; set; }

    [InverseProperty("Driver")]
    public virtual DriverAssignment? DriverAssignment { get; set; }

    [InverseProperty("Driver")]
    public virtual ICollection<DriverLineup> DriverLineups { get; set; } = new List<DriverLineup>();

    [InverseProperty("Driver")]
    public virtual ICollection<Trip> Trips { get; set; } = new List<Trip>();

    [ForeignKey("UserId")]
    [InverseProperty("Driver")]
    public virtual User User { get; set; } = null!;
}
