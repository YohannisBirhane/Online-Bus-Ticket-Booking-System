using System.ComponentModel.DataAnnotations;

namespace BusTicketBooking.API.DTOs;

public static class SystemPermissions
{
    public static readonly string[] All =
    [
        "ManageUsers",
        "ManageDrivers",
        "ManageFleet",
        "ManageRoutes",
        "ManageTrips",
        "ManageBookings",
        "ManageTickets",
        "VerifyTickets",
        "ViewPayments",
        "ProcessPayments",
        "ProcessRefunds",
        "ManageSettings"
    ];

    public static readonly string[] SupportedCurrencies = ["ETB", "USD"];
    public static readonly string[] SupportedDateFormats = ["yyyy-MM-dd", "dd/MM/yyyy", "MM/dd/yyyy"];
}

public sealed record SystemSettingsDto(
    string SystemName,
    string? SystemLogoPath,
    string ContactEmail,
    string ContactPhone,
    string ContactAddress,
    bool AllowTicketCancellation,
    int CancellationNoticeHours,
    decimal RefundFeePercent,
    int SeatHoldMinutes,
    int MaxSeatsPerBooking,
    bool EnableCashPayments,
    bool EnableTelebirr,
    bool EnableCbeBirr,
    bool EnableChapa,
    bool EnableCardPayments,
    string Currency,
    int PaymentTimeoutMinutes,
    bool AllowRefunds,
    bool EnableBookingNotifications,
    bool EnablePaymentNotifications,
    bool EnableTripDelayAlerts,
    bool EnableDriverAssignmentAlerts,
    int DefaultPageSize,
    string DateFormat,
    bool AutoArchiveCompletedTrips,
    bool MaintenanceMode,
    DateTime UpdatedAt);

public sealed class UpdateSystemSettingsDto
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string SystemName { get; set; } = string.Empty;

    [StringLength(500)]
    public string? SystemLogoPath { get; set; }

    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string ContactEmail { get; set; } = string.Empty;

    [Required]
    [StringLength(30, MinimumLength = 5)]
    public string ContactPhone { get; set; } = string.Empty;

    [Required]
    [StringLength(250, MinimumLength = 3)]
    public string ContactAddress { get; set; } = string.Empty;

    public bool AllowTicketCancellation { get; set; }

    [Range(0, 72)]
    public int CancellationNoticeHours { get; set; }

    [Range(0, 50)]
    public decimal RefundFeePercent { get; set; }

    [Range(5, 60)]
    public int SeatHoldMinutes { get; set; }

    [Range(1, 10)]
    public int MaxSeatsPerBooking { get; set; }

    public bool EnableCashPayments { get; set; }
    public bool EnableTelebirr { get; set; }
    public bool EnableCbeBirr { get; set; }
    public bool EnableChapa { get; set; }
    public bool EnableCardPayments { get; set; }

    [Required]
    [StringLength(10)]
    public string Currency { get; set; } = "ETB";

    [Range(5, 60)]
    public int PaymentTimeoutMinutes { get; set; }

    public bool AllowRefunds { get; set; }

    public bool EnableBookingNotifications { get; set; }
    public bool EnablePaymentNotifications { get; set; }
    public bool EnableTripDelayAlerts { get; set; }
    public bool EnableDriverAssignmentAlerts { get; set; }

    [Range(10, 100)]
    public int DefaultPageSize { get; set; }

    [Required]
    [StringLength(30)]
    public string DateFormat { get; set; } = "yyyy-MM-dd";

    public bool AutoArchiveCompletedTrips { get; set; }
    public bool MaintenanceMode { get; set; }
}

public sealed record RolePermissionDto(
    short RoleId,
    string RoleName,
    string Description,
    int UserCount,
    IReadOnlyList<string> Permissions);

public sealed class UpdateRolePermissionDto
{
    [StringLength(250)]
    public string Description { get; set; } = string.Empty;

    [Required]
    public List<string> Permissions { get; set; } = [];
}

public sealed record SystemSettingsBundleDto(
    SystemSettingsDto Settings,
    IReadOnlyList<RolePermissionDto> Roles,
    IReadOnlyList<string> AvailablePermissions);
