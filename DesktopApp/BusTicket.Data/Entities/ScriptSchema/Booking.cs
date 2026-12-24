using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index("PassengerId", "BookedAt", Name = "IX_Bookings_Passenger")]
[Index("BookingReference", Name = "UQ_Bookings_Reference", IsUnique = true)]
public partial class Booking
{
    [Key]
    [Column("booking_id")]
    public long BookingId { get; set; }

    [Column("booking_reference")]
    [StringLength(30)]
    [Unicode(false)]
    public string BookingReference { get; set; } = null!;

    [Column("passenger_id")]
    public Guid PassengerId { get; set; }

    [Column("trip_id")]
    public long TripId { get; set; }

    [Column("booking_status")]
    [StringLength(20)]
    [Unicode(false)]
    public string BookingStatus { get; set; } = null!;

    [Column("total_amount", TypeName = "decimal(10, 2)")]
    public decimal TotalAmount { get; set; }

    [Column("booked_at")]
    [Precision(0)]
    public DateTime BookedAt { get; set; }

    [Column("updated_at")]
    [Precision(0)]
    public DateTime? UpdatedAt { get; set; }

    [InverseProperty("Booking")]
    public virtual ICollection<BookingSeat> BookingSeats { get; set; } = new List<BookingSeat>();

    [ForeignKey("PassengerId")]
    [InverseProperty("Bookings")]
    public virtual User Passenger { get; set; } = null!;

    [InverseProperty("Booking")]
    public virtual ICollection<Payment> Payments { get; set; } = new List<Payment>();

    [ForeignKey("TripId")]
    [InverseProperty("Bookings")]
    public virtual Trip Trip { get; set; } = null!;
}
