using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

[Index(nameof(InquiryCode), Name = "UQ_CustomerInquiries_Code", IsUnique = true)]
public sealed class CustomerInquiry
{
    [Key]
    [Column("inquiry_id")]
    public long InquiryId { get; set; }

    [Column("inquiry_code")]
    [StringLength(30)]
    [Unicode(false)]
    public string InquiryCode { get; set; } = null!;

    [Column("passenger_name")]
    [StringLength(100)]
    public string PassengerName { get; set; } = null!;

    [Column("contact_phone")]
    [StringLength(20)]
    [Unicode(false)]
    public string ContactPhone { get; set; } = null!;

    [Column("category")]
    [StringLength(30)]
    [Unicode(false)]
    public string Category { get; set; } = null!;

    [Column("subject")]
    [StringLength(150)]
    public string Subject { get; set; } = null!;

    [Column("details")]
    public string Details { get; set; } = null!;

    [Column("status")]
    [StringLength(20)]
    [Unicode(false)]
    public string Status { get; set; } = null!;

    [Column("recorded_at")]
    [Precision(0)]
    public DateTime RecordedAt { get; set; }

    [Column("attended_by")]
    [StringLength(100)]
    public string? AttendedBy { get; set; }

    [Column("resolution_notes")]
    public string? ResolutionNotes { get; set; }
}
