using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index("DriverId", "BusId", Name = "UQ_Buses_DriverBus", IsUnique = true)]
[Index("PlateNumber", Name = "UQ_Buses_Plate", IsUnique = true)]
public partial class Bus
{
    [Key]
    [Column("bus_id")]
    public long BusId { get; set; }

    [Column("bus_level_id")]
    public short BusLevelId { get; set; }

    [Column("plate_number")]
    [StringLength(20)]
    [Unicode(false)]
    public string PlateNumber { get; set; } = null!;

    [Column("bus_name")]
    [StringLength(100)]
    public string? BusName { get; set; }

    [Column("bus_model")]
    [StringLength(50)]
    [Unicode(false)]
    public string? BusModel { get; set; }

    [Column("manufacturer")]
    [StringLength(50)]
    [Unicode(false)]
    public string? Manufacturer { get; set; }

    [Column("manufacturer_year")]
    public short? ManufacturerYear { get; set; }

    [Column("bus_type")]
    [StringLength(50)]
    [Unicode(false)]
    public string? BusType { get; set; }

    [Column("status")]
    [StringLength(20)]
    [Unicode(false)]
    public string Status { get; set; } = null!;

    [Column("created_at")]
    [Precision(0)]
    public DateTime CreatedAt { get; set; }

    [Column("seat_capacity")]
    public int SeatCapacity { get; set; }

    [Column("license_number")]
    [StringLength(50)]
    [Unicode(false)]
    public string? LicenseNumber { get; set; }

    [Column("license_expiry")]
    public DateOnly? LicenseExpiry { get; set; }

    [Required]
    [Column("driver_id")]
    public Guid? DriverId { get; set; }

    [ForeignKey("BusLevelId")]
    [InverseProperty("Buses")]
    public virtual BusLevel BusLevel { get; set; } = null!;

    [ForeignKey("DriverId")]
    [InverseProperty("Bus")]
    public virtual Driver? Driver { get; set; }

    [InverseProperty("Bus")]
    public virtual DriverAssignment? DriverAssignmentBus { get; set; }

    [InverseProperty("BusNavigation")]
    public virtual ICollection<DriverAssignment> DriverAssignmentBusNavigations { get; set; } = new List<DriverAssignment>();

    [InverseProperty("Bus")]
    public virtual ICollection<Trip> Trips { get; set; } = new List<Trip>();
}
