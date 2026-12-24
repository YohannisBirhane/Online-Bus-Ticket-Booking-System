using BusTicketBooking.API.DTOs;
using BusTicketBooking.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicketBooking.API.Controllers;

[ApiController]
[Route("api/profile")]
[Authorize]
public sealed class MobileProfileController(
    IMobileBookingService bookingService,
    ILogger<MobileProfileController> logger) : ControllerBase
{
    [HttpGet]
    public Task<IActionResult> GetProfile(CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.GetUserProfileAsync(userId, cancellationToken)),
            logger,
            "Could not load profile.");
    }

    [HttpPut]
    public Task<IActionResult> UpdateProfile(
        [FromBody] ProfileUpdateRequest request,
        CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.UpdateProfileAsync(userId, request, cancellationToken)),
            logger,
            "Could not update your profile.");
    }

    [HttpPut("password")]
    public Task<IActionResult> ChangePassword(
        [FromBody] MobileChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () =>
            {
                await bookingService.ChangePasswordAsync(userId, request, cancellationToken);
                return NoContent();
            },
            logger,
            "Could not update your password.");
    }
}
