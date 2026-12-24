using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index("TripId", "SeatNumber", Name = "UQ_TripSeats_Trip_SeatNumber", IsUnique = true)]
public partial class TripSeat
{
    [Key]
    [Column("trip_seat_id")]
    public long TripSeatId { get; set; }

    [Column("trip_id")]
    public long TripId { get; set; }

    [Column("seat_status")]
    [StringLength(20)]
    [Unicode(false)]
    public string SeatStatus { get; set; } = null!;

    [Column("hold_expires_at")]
    [Precision(0)]
    public DateTime? HoldExpiresAt { get; set; }

    [Column("seat_number")]
    [StringLength(10)]
    [Unicode(false)]
    public string SeatNumber { get; set; } = null!;

    [InverseProperty("TripSeat")]
    public virtual BookingSeat? BookingSeat { get; set; }

    [ForeignKey("TripId")]
    [InverseProperty("TripSeats")]
    public virtual Trip Trip { get; set; } = null!;
}
