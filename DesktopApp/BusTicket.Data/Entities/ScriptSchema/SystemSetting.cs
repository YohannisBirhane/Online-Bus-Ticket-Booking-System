using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace BusTicket.Data.Entities.ScriptSchema;

public partial class SystemSetting
{
    [Key]
    [Column("setting_id")]
    public int SettingId { get; set; }

    // 1. System Information
    [Column("system_name")]
    [StringLength(150)]
    public string SystemName { get; set; } = null!;

    [Column("system_logo_path")]
    [StringLength(500)]
    public string? SystemLogoPath { get; set; }

    [Column("contact_email")]
    [StringLength(254)]
    [Unicode(false)]
    public string ContactEmail { get; set; } = null!;

    [Column("contact_phone")]
    [StringLength(30)]
    [Unicode(false)]
    public string ContactPhone { get; set; } = null!;

    [Column("contact_address")]
    [StringLength(250)]
    public string ContactAddress { get; set; } = null!;

    // 2. Ticket and Booking Settings
    [Column("allow_ticket_cancellation")]
    public bool AllowTicketCancellation { get; set; }

    [Column("cancellation_notice_hours")]
    public int CancellationNoticeHours { get; set; }

    [Column("refund_fee_percent", TypeName = "decimal(5, 2)")]
    public decimal RefundFeePercent { get; set; }

    [Column("seat_hold_minutes")]
    public int SeatHoldMinutes { get; set; }

    [Column("max_seats_per_booking")]
    public int MaxSeatsPerBooking { get; set; }

    // 3. Payment Settings
    [Column("enable_cash_payments")]
    public bool EnableCashPayments { get; set; }

    [Column("enable_telebirr")]
    public bool EnableTelebirr { get; set; }

    [Column("enable_cbe_birr")]
    public bool EnableCbeBirr { get; set; }

    [Column("enable_chapa")]
    public bool EnableChapa { get; set; }

    [Column("enable_card_payments")]
    public bool EnableCardPayments { get; set; }

    [Column("currency")]
    [StringLength(10)]
    [Unicode(false)]
    public string Currency { get; set; } = null!;

    [Column("payment_timeout_minutes")]
    public int PaymentTimeoutMinutes { get; set; }

    [Column("allow_refunds")]
    public bool AllowRefunds { get; set; }

    // 4. Notification Settings
    [Column("enable_booking_notifications")]
    public bool EnableBookingNotifications { get; set; }

    [Column("enable_payment_notifications")]
    public bool EnablePaymentNotifications { get; set; }

    [Column("enable_trip_delay_alerts")]
    public bool EnableTripDelayAlerts { get; set; }

    [Column("enable_driver_assignment_alerts")]
    public bool EnableDriverAssignmentAlerts { get; set; }

    // 5. General Preferences
    [Column("default_page_size")]
    public int DefaultPageSize { get; set; }

    [Column("date_format")]
    [StringLength(30)]
    [Unicode(false)]
    public string DateFormat { get; set; } = null!;

    [Column("auto_archive_completed_trips")]
    public bool AutoArchiveCompletedTrips { get; set; }

    [Column("maintenance_mode")]
    public bool MaintenanceMode { get; set; }

    [Column("updated_at")]
    [Precision(0)]
    public DateTime UpdatedAt { get; set; }

    [Column("updated_by_user_id")]
    public Guid? UpdatedByUserId { get; set; }
}
