using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

public partial class BookingSeat
{
    [Key]
    [Column("booking_seat_id")]
    public long BookingSeatId { get; set; }

    [Column("booking_id")]
    public long BookingId { get; set; }

    [Column("trip_seat_id")]
    public long TripSeatId { get; set; }

    [Column("seat_price", TypeName = "decimal(10, 2)")]
    public decimal SeatPrice { get; set; }

    [Column("booking_seat_status")]
    [StringLength(20)]
    [Unicode(false)]
    public string BookingSeatStatus { get; set; } = null!;

    [Column("created_at")]
    [Precision(0)]
    public DateTime CreatedAt { get; set; }

    [ForeignKey("BookingId")]
    [InverseProperty("BookingSeats")]
    public virtual Booking Booking { get; set; } = null!;

    [InverseProperty("BookingSeat")]
    public virtual Ticket? Ticket { get; set; }

    [ForeignKey("TripSeatId")]
    [InverseProperty("BookingSeat")]
    public virtual TripSeat TripSeat { get; set; } = null!;
}
