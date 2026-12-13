using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index("BookingSeatId", Name = "UQ_Tickets_BookingSeat", IsUnique = true)]
[Index("TicketNumber", Name = "UQ_Tickets_Number", IsUnique = true)]
[Index("QrCodeToken", Name = "UQ_Tickets_QRToken", IsUnique = true)]
[Index("IssuedByUserId", "IssuedAt", Name = "IX_Tickets_IssuedBy")]
public partial class Ticket
{
    [Key]
    [Column("ticket_id")]
    public long TicketId { get; set; }

    [Column("booking_seat_id")]
    public long BookingSeatId { get; set; }

    [Column("ticket_number")]
    [StringLength(30)]
    [Unicode(false)]
    public string TicketNumber { get; set; } = null!;

    [Column("qr_code_token")]
    public Guid QrCodeToken { get; set; }

    [Column("ticket_status")]
    [StringLength(20)]
    [Unicode(false)]
    public string TicketStatus { get; set; } = null!;

    [Column("issued_at")]
    [Precision(0)]
    public DateTime IssuedAt { get; set; }

    [Column("used_at")]
    [Precision(0)]
    public DateTime? UsedAt { get; set; }

    [Column("issued_by_user_id")]
    public Guid? IssuedByUserId { get; set; }

    [ForeignKey("BookingSeatId")]
    [InverseProperty("Ticket")]
    public virtual BookingSeat BookingSeat { get; set; } = null!;

    [ForeignKey("IssuedByUserId")]
    [InverseProperty("IssuedTickets")]
    public virtual User? IssuedByUser { get; set; }

    [InverseProperty("Ticket")]
    public virtual TicketScan? TicketScan { get; set; }
}
