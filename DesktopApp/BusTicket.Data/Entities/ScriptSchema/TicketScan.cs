using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

public partial class TicketScan
{
    [Key]
    [Column("scan_id")]
    public long ScanId { get; set; }

    [Column("ticket_id")]
    public long TicketId { get; set; }

    [Column("scanned_by")]
    public Guid ScannedBy { get; set; }

    [Column("scan_result")]
    [StringLength(20)]
    [Unicode(false)]
    public string ScanResult { get; set; } = null!;

    [Column("scanned_at")]
    [Precision(0)]
    public DateTime ScannedAt { get; set; }

    [ForeignKey("ScannedBy")]
    [InverseProperty("TicketScans")]
    public virtual User ScannedByNavigation { get; set; } = null!;

    [ForeignKey("TicketId")]
    [InverseProperty("TicketScan")]
    public virtual Ticket Ticket { get; set; } = null!;
}
