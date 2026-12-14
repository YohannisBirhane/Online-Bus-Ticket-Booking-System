using System.ComponentModel.DataAnnotations;
using BusTicket.Data.Context.ScriptSchema;
using BusTicket.Data.Entities;
using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.EntityFrameworkCore;

namespace BusTicketBooking.API.Services;

public sealed partial class SystemSettingsService(ScriptDbContext context) : ISystemSettingsService
{
    public const int PrimarySettingId = 1;

    public static SystemSetting CreateDefaultSetting(Guid? updatedByUserId = null) => new()
    {
        SettingId = PrimarySettingId,
        SystemName = "Ethio Bus Transportation Services",
        SystemLogoPath = null,
        ContactEmail = "support@ethiobus.et",
        ContactPhone = "+251 11 551 2233",
        ContactAddress = "Autobus Tera National Station, Addis Ababa",
        AllowTicketCancellation = true,
        CancellationNoticeHours = 2,
        RefundFeePercent = 10m,
        SeatHoldMinutes = 15,
        MaxSeatsPerBooking = 5,
        EnableCashPayments = true,
        EnableTelebirr = true,
        EnableCbeBirr = true,
        EnableChapa = true,
        EnableCardPayments = true,
        Currency = "ETB",
        PaymentTimeoutMinutes = 15,
        AllowRefunds = true,
        EnableBookingNotifications = true,
        EnablePaymentNotifications = true,
        EnableTripDelayAlerts = true,
        EnableDriverAssignmentAlerts = true,
        DefaultPageSize = 25,
        DateFormat = "yyyy-MM-dd",
        AutoArchiveCompletedTrips = true,
        MaintenanceMode = false,
        UpdatedAt = DateTime.UtcNow,
        UpdatedByUserId = updatedByUserId
    };

    public static string GetDefaultPermissions(string roleName) => roleName switch
    {
        UserRoles.Administrator => string.Join(",", SystemPermissions.All),
        UserRoles.TicketOfficer => "ManageBookings,ManageTickets,VerifyTickets,ViewPayments,ProcessPayments,ProcessRefunds",
        UserRoles.Driver => "VerifyTickets",
        UserRoles.BusManager => "ManageFleet,ManageRoutes,ManageTrips,ManageDrivers",
        UserRoles.Passenger => "ManageBookings",
        _ => string.Empty
    };

    public async Task<SystemSettingsBundleDto> GetBundleAsync(CancellationToken cancellationToken)
    {
        var setting = await EnsureDefaultsAsync(cancellationToken);
        var roles = await LoadRoleDtosAsync(cancellationToken);
        return new SystemSettingsBundleDto(ToDto(setting), roles, SystemPermissions.All);
    }

    public async Task<ServiceResult<SystemSettingsDto>> UpdateSettingsAsync(
        UpdateSystemSettingsDto dto,
        Guid? updatedByUserId,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateSettings(dto);
        if (validationError is not null)
        {
            return new ServiceResult<SystemSettingsDto>(false, StatusCodes.Status400BadRequest, validationError);
        }

        var setting = await EnsureDefaultsAsync(cancellationToken);

        setting.SystemName = dto.SystemName.Trim();
        setting.SystemLogoPath = string.IsNullOrWhiteSpace(dto.SystemLogoPath) ? null : dto.SystemLogoPath.Trim();
        setting.ContactEmail = dto.ContactEmail.Trim();
        setting.ContactPhone = dto.ContactPhone.Trim();
        setting.ContactAddress = dto.ContactAddress.Trim();

        setting.AllowTicketCancellation = dto.AllowTicketCancellation;
        setting.CancellationNoticeHours = dto.CancellationNoticeHours;
        setting.RefundFeePercent = dto.RefundFeePercent;
        setting.SeatHoldMinutes = dto.SeatHoldMinutes;
        setting.MaxSeatsPerBooking = dto.MaxSeatsPerBooking;

        setting.EnableCashPayments = dto.EnableCashPayments;
        setting.EnableTelebirr = dto.EnableTelebirr;
        setting.EnableCbeBirr = dto.EnableCbeBirr;
        setting.EnableChapa = dto.EnableChapa;
        setting.EnableCardPayments = dto.EnableCardPayments;
        setting.Currency = dto.Currency.Trim().ToUpperInvariant();
        setting.PaymentTimeoutMinutes = dto.PaymentTimeoutMinutes;
        setting.AllowRefunds = dto.AllowRefunds;

        setting.EnableBookingNotifications = dto.EnableBookingNotifications;
        setting.EnablePaymentNotifications = dto.EnablePaymentNotifications;
        setting.EnableTripDelayAlerts = dto.EnableTripDelayAlerts;
        setting.EnableDriverAssignmentAlerts = dto.EnableDriverAssignmentAlerts;

        setting.DefaultPageSize = dto.DefaultPageSize;
        setting.DateFormat = dto.DateFormat.Trim();
        setting.AutoArchiveCompletedTrips = dto.AutoArchiveCompletedTrips;
        setting.MaintenanceMode = dto.MaintenanceMode;
        setting.UpdatedAt = DateTime.UtcNow;
        setting.UpdatedByUserId = updatedByUserId;

        await context.SaveChangesAsync(cancellationToken);
        return new ServiceResult<SystemSettingsDto>(true, StatusCodes.Status200OK, "System settings updated.", ToDto(setting));
    }

    private async Task<SystemSetting> EnsureDefaultsAsync(CancellationToken cancellationToken)
    {
        var setting = await context.SystemSettings
            .FirstOrDefaultAsync(item => item.SettingId == PrimarySettingId, cancellationToken);
        bool changed = false;

        if (setting is null)
        {
            setting = CreateDefaultSetting();
            context.SystemSettings.Add(setting);
            changed = true;
        }

        var roles = await context.Roles.ToListAsync(cancellationToken);
        foreach (var role in roles)
        {
            if (string.IsNullOrWhiteSpace(role.Permissions))
            {
                role.Permissions = GetDefaultPermissions(role.RoleName);
                changed = true;
            }
        }

        if (changed)
        {
            await context.SaveChangesAsync(cancellationToken);
        }

        return setting;
    }

    private async Task<IReadOnlyList<RolePermissionDto>> LoadRoleDtosAsync(CancellationToken cancellationToken)
    {
        var roles = await context.Roles
            .AsNoTracking()
            .Include(role => role.Users)
            .OrderBy(role => role.RoleId)
            .ToListAsync(cancellationToken);
        return roles.Select(ToRoleDto).ToList();
    }

    private static string? ValidateSettings(UpdateSystemSettingsDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.SystemName))
            return "System name is required.";
        if (string.IsNullOrWhiteSpace(dto.ContactEmail) || !new EmailAddressAttribute().IsValid(dto.ContactEmail.Trim()))
            return "Enter a valid contact email address.";
        if (string.IsNullOrWhiteSpace(dto.ContactPhone) || dto.ContactPhone.Trim().Length < 5)
            return "Enter a valid contact phone number.";
        if (string.IsNullOrWhiteSpace(dto.ContactAddress))
            return "Contact address is required.";
        if (!dto.EnableCashPayments && !dto.EnableTelebirr && !dto.EnableCbeBirr && !dto.EnableChapa && !dto.EnableCardPayments)
            return "At least one supported payment method must remain enabled.";
        if (!SystemPermissions.SupportedCurrencies.Contains(dto.Currency.Trim(), StringComparer.OrdinalIgnoreCase))
            return $"Currency must be one of: {string.Join(", ", SystemPermissions.SupportedCurrencies)}.";
        if (!SystemPermissions.SupportedDateFormats.Contains(dto.DateFormat.Trim(), StringComparer.Ordinal))
            return $"Date format must be one of: {string.Join(", ", SystemPermissions.SupportedDateFormats)}.";
        return null;
    }
}
