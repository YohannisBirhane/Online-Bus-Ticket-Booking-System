using System.ComponentModel.DataAnnotations;

namespace BusTicket.Data.Entities;

public class CustomerInquiry
{
    public int Id { get; set; }

    [Required]
    [MaxLength(20)]
    public string InquiryCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string PassengerName { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string ContactPhone { get; set; } = string.Empty;

    [Required]
    [MaxLength(40)]
    public string Category { get; set; } = "Schedule Inquiry";

    [Required]
    [MaxLength(120)]
    public string Subject { get; set; } = string.Empty;

    [Required]
    [MaxLength(1000)]
    public string Details { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    public string Status { get; set; } = "Pending";

    public DateTime RecordedDate { get; set; } = DateTime.UtcNow;

    [MaxLength(100)]
    public string AttendedBy { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string ResolutionNotes { get; set; } = string.Empty;
}
