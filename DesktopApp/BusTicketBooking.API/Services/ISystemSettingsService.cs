using BusTicketBooking.API.DTOs;

namespace BusTicketBooking.API.Services;

public interface ISystemSettingsService
{
    Task<SystemSettingsBundleDto> GetBundleAsync(CancellationToken cancellationToken);

    Task<ServiceResult<SystemSettingsDto>> UpdateSettingsAsync(
        UpdateSystemSettingsDto dto,
        Guid? updatedByUserId,
        CancellationToken cancellationToken);

    Task<ServiceResult<RolePermissionDto>> UpdateRolePermissionsAsync(
        short roleId,
        UpdateRolePermissionDto dto,
        CancellationToken cancellationToken);

    Task<SystemSettingsBundleDto> ResetDefaultsAsync(
        Guid? updatedByUserId,
        CancellationToken cancellationToken);
}
