using System.Security.Claims;
using BusTicket.Data.Entities;
using BusTicketBooking.API.DTOs;
using BusTicketBooking.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicketBooking.API.Controllers;

/// <summary>Administrator-only endpoints for system settings and role permissions.</summary>
[ApiController]
[Route("api/settings")]
[Authorize(Roles = UserRoles.Administrator)]
[Tags("System Settings")]
public sealed class SettingsController(ISystemSettingsService settingsService) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<SystemSettingsBundleDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SystemSettingsBundleDto>> GetAll(CancellationToken cancellationToken) =>
        Ok(await settingsService.GetBundleAsync(cancellationToken));

    [HttpPut]
    [ProducesResponseType<SystemSettingsDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdateSettings(
        [FromBody] UpdateSystemSettingsDto dto,
        CancellationToken cancellationToken)
    {
        var userId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsed)
            ? parsed
            : (Guid?)null;

        var result = await settingsService.UpdateSettingsAsync(dto, userId, cancellationToken);
        return result.Success
            ? Ok(result.Data)
            : StatusCode(result.StatusCode, new { message = result.Message });
    }

    [HttpPut("roles/{roleId:int}")]
    [ProducesResponseType<RolePermissionDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateRolePermissions(
        short roleId,
        [FromBody] UpdateRolePermissionDto dto,
        CancellationToken cancellationToken)
    {
        var result = await settingsService.UpdateRolePermissionsAsync(roleId, dto, cancellationToken);
        return result.Success
            ? Ok(result.Data)
            : StatusCode(result.StatusCode, new { message = result.Message });
    }

    [HttpPost("reset")]
    [ProducesResponseType<SystemSettingsBundleDto>(StatusCodes.Status200OK)]
    public async Task<ActionResult<SystemSettingsBundleDto>> ResetDefaults(CancellationToken cancellationToken)
    {
        var userId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var parsed)
            ? parsed
            : (Guid?)null;
        return Ok(await settingsService.ResetDefaultsAsync(userId, cancellationToken));
    }
}
