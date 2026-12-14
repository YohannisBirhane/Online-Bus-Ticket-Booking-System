using BusTicket.Data.Entities;
using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.EntityFrameworkCore;

namespace BusTicketBooking.API.Services;

public sealed partial class SystemSettingsService
{
    public async Task<ServiceResult<RolePermissionDto>> UpdateRolePermissionsAsync(
        short roleId,
        UpdateRolePermissionDto dto,
        CancellationToken cancellationToken)
    {
        var role = await context.Roles
            .Include(item => item.Users)
            .FirstOrDefaultAsync(item => item.RoleId == roleId, cancellationToken);
        if (role is null)
        {
            return new ServiceResult<RolePermissionDto>(false, StatusCodes.Status404NotFound, "Role not found.");
        }

        var normalizedPermissions = dto.Permissions
            .Where(permission => !string.IsNullOrWhiteSpace(permission))
            .Select(permission => permission.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var invalid = normalizedPermissions
            .Where(permission => !SystemPermissions.All.Contains(permission, StringComparer.OrdinalIgnoreCase))
            .ToList();
        if (invalid.Count > 0)
        {
            return new ServiceResult<RolePermissionDto>(
                false,
                StatusCodes.Status400BadRequest,
                $"Unknown permission(s): {string.Join(", ", invalid)}.");
        }

        // Canonical casing from SystemPermissions.All
        var canonical = SystemPermissions.All
            .Where(permission => normalizedPermissions.Contains(permission, StringComparer.OrdinalIgnoreCase))
            .ToList();

        if (role.RoleName.Equals(UserRoles.Administrator, StringComparison.OrdinalIgnoreCase) &&
            (!canonical.Contains("ManageSettings") || !canonical.Contains("ManageUsers")))
        {
            return new ServiceResult<RolePermissionDto>(
                false,
                StatusCodes.Status400BadRequest,
                "The Administrator role must retain ManageUsers and ManageSettings permissions.");
        }

        role.Description = string.IsNullOrWhiteSpace(dto.Description)
            ? role.Description
            : dto.Description.Trim();
        role.Permissions = string.Join(",", canonical);

        await context.SaveChangesAsync(cancellationToken);
        return new ServiceResult<RolePermissionDto>(
            true,
            StatusCodes.Status200OK,
            $"Permissions for '{role.RoleName}' updated.",
            ToRoleDto(role));
    }

    public async Task<SystemSettingsBundleDto> ResetDefaultsAsync(
        Guid? updatedByUserId,
        CancellationToken cancellationToken)
    {
        var defaults = CreateDefaultSetting(updatedByUserId);
        var existing = await context.SystemSettings
            .FirstOrDefaultAsync(item => item.SettingId == PrimarySettingId, cancellationToken);

        if (existing is null)
        {
            context.SystemSettings.Add(defaults);
        }
        else
        {
            existing.SystemName = defaults.SystemName;
            existing.SystemLogoPath = defaults.SystemLogoPath;
            existing.ContactEmail = defaults.ContactEmail;
            existing.ContactPhone = defaults.ContactPhone;
            existing.ContactAddress = defaults.ContactAddress;
            existing.AllowTicketCancellation = defaults.AllowTicketCancellation;
            existing.CancellationNoticeHours = defaults.CancellationNoticeHours;
            existing.RefundFeePercent = defaults.RefundFeePercent;
            existing.SeatHoldMinutes = defaults.SeatHoldMinutes;
            existing.MaxSeatsPerBooking = defaults.MaxSeatsPerBooking;
            existing.EnableCashPayments = defaults.EnableCashPayments;
            existing.EnableTelebirr = defaults.EnableTelebirr;
            existing.EnableCbeBirr = defaults.EnableCbeBirr;
            existing.EnableChapa = defaults.EnableChapa;
            existing.EnableCardPayments = defaults.EnableCardPayments;
            existing.Currency = defaults.Currency;
            existing.PaymentTimeoutMinutes = defaults.PaymentTimeoutMinutes;
            existing.AllowRefunds = defaults.AllowRefunds;
            existing.EnableBookingNotifications = defaults.EnableBookingNotifications;
            existing.EnablePaymentNotifications = defaults.EnablePaymentNotifications;
            existing.EnableTripDelayAlerts = defaults.EnableTripDelayAlerts;
            existing.EnableDriverAssignmentAlerts = defaults.EnableDriverAssignmentAlerts;
            existing.DefaultPageSize = defaults.DefaultPageSize;
            existing.DateFormat = defaults.DateFormat;
            existing.AutoArchiveCompletedTrips = defaults.AutoArchiveCompletedTrips;
            existing.MaintenanceMode = defaults.MaintenanceMode;
            existing.UpdatedAt = DateTime.UtcNow;
            existing.UpdatedByUserId = updatedByUserId;
        }

        await context.SaveChangesAsync(cancellationToken);
        var saved = existing ?? defaults;
        var roles = await LoadRoleDtosAsync(cancellationToken);
        return new SystemSettingsBundleDto(ToDto(saved), roles, SystemPermissions.All);
    }

    private static SystemSettingsDto ToDto(SystemSetting s) => new(
        s.SystemName,
        s.SystemLogoPath,
        s.ContactEmail,
        s.ContactPhone,
        s.ContactAddress,
        s.AllowTicketCancellation,
        s.CancellationNoticeHours,
        s.RefundFeePercent,
        s.SeatHoldMinutes,
        s.MaxSeatsPerBooking,
        s.EnableCashPayments,
        s.EnableTelebirr,
        s.EnableCbeBirr,
        s.EnableChapa,
        s.EnableCardPayments,
        s.Currency,
        s.PaymentTimeoutMinutes,
        s.AllowRefunds,
        s.EnableBookingNotifications,
        s.EnablePaymentNotifications,
        s.EnableTripDelayAlerts,
        s.EnableDriverAssignmentAlerts,
        s.DefaultPageSize,
        s.DateFormat,
        s.AutoArchiveCompletedTrips,
        s.MaintenanceMode,
        DateTime.SpecifyKind(s.UpdatedAt, DateTimeKind.Utc));

    private static RolePermissionDto ToRoleDto(Role role)
    {
        var raw = string.IsNullOrWhiteSpace(role.Permissions)
            ? GetDefaultPermissions(role.RoleName)
            : role.Permissions;
        var permissions = raw
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new RolePermissionDto(
            role.RoleId,
            role.RoleName,
            role.Description ?? string.Empty,
            role.Users.Count,
            permissions);
    }
}
