using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index("BookingId", "PaymentStatus", Name = "IX_Payments_Booking")]
public partial class Payment
{
    [Key]
    [Column("payment_id")]
    public long PaymentId { get; set; }

    [Column("booking_id")]
    public long BookingId { get; set; }

    [Column("payment_provider")]
    [StringLength(30)]
    [Unicode(false)]
    public string PaymentProvider { get; set; } = null!;

    [Column("transaction_reference")]
    [StringLength(100)]
    [Unicode(false)]
    public string? TransactionReference { get; set; }

    [Column("amount", TypeName = "decimal(10, 2)")]
    public decimal Amount { get; set; }

    [Column("currency")]
    [StringLength(10)]
    [Unicode(false)]
    public string Currency { get; set; } = null!;

    [Column("payment_status")]
    [StringLength(20)]
    [Unicode(false)]
    public string PaymentStatus { get; set; } = null!;

    [Column("paid_at")]
    [Precision(0)]
    public DateTime? PaidAt { get; set; }

    [Column("created_at")]
    [Precision(0)]
    public DateTime CreatedAt { get; set; }

    [ForeignKey("BookingId")]
    [InverseProperty("Payments")]
    public virtual Booking Booking { get; set; } = null!;
}
