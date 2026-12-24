using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index("DriverId", "DepartureTime", Name = "IX_Trips_Driver")]
[Index("RouteId", "DepartureTime", "TripStatus", Name = "IX_Trips_Search")]
[Index("TripId", "BusId", Name = "UQ_Trips_Trip_Bus", IsUnique = true)]
public partial class Trip
{
    [Key]
    [Column("trip_id")]
    public long TripId { get; set; }

    [Column("route_id")]
    public long RouteId { get; set; }

    [Column("bus_id")]
    public long BusId { get; set; }

    [Column("driver_id")]
    public Guid DriverId { get; set; }

    [Column("created_by")]
    public Guid CreatedBy { get; set; }

    [Column("departure_time")]
    [Precision(0)]
    public DateTime DepartureTime { get; set; }

    [Column("expected_arrival")]
    [Precision(0)]
    public DateTime ExpectedArrival { get; set; }

    [Column("actual_departure")]
    [Precision(0)]
    public DateTime? ActualDeparture { get; set; }

    [Column("actual_arrival")]
    [Precision(0)]
    public DateTime? ActualArrival { get; set; }

    [Column("trip_status")]
    [StringLength(20)]
    [Unicode(false)]
    public string TripStatus { get; set; } = null!;

    [Column("created_at")]
    [Precision(0)]
    public DateTime CreatedAt { get; set; }

    [Column("updated_at")]
    [Precision(0)]
    public DateTime? UpdatedAt { get; set; }

    [InverseProperty("Trip")]
    public virtual ICollection<Booking> Bookings { get; set; } = new List<Booking>();

    [ForeignKey("BusId")]
    [InverseProperty("Trips")]
    public virtual Bus Bus { get; set; } = null!;

    [ForeignKey("CreatedBy")]
    [InverseProperty("Trips")]
    public virtual User CreatedByNavigation { get; set; } = null!;

    [ForeignKey("DriverId")]
    [InverseProperty("Trips")]
    public virtual Driver Driver { get; set; } = null!;

    [ForeignKey("DriverId, BusId, RouteId")]
    [InverseProperty("Trips")]
    public virtual DriverAssignment DriverAssignment { get; set; } = null!;

    [InverseProperty("Trip")]
    public virtual ICollection<Feedback> Feedbacks { get; set; } = new List<Feedback>();

    [ForeignKey("RouteId")]
    [InverseProperty("Trips")]
    public virtual Route Route { get; set; } = null!;

    [InverseProperty("Trip")]
    public virtual ICollection<TripSeat> TripSeats { get; set; } = new List<TripSeat>();
}
