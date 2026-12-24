using BusTicket.Data.Entities;
using BusTicketBooking.API.DTOs;
using BusTicketBooking.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicketBooking.API.Controllers;

[ApiController]
[Route("api/lineup")]
[Authorize(Roles = UserRoles.LineupManager)]
public sealed class LineupController(
    IMobileBookingService bookingService,
    ILogger<LineupController> logger) : ControllerBase
{
    [HttpGet("dashboard")]
    public Task<IActionResult> GetDashboard(CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.GetLineupManagerDashboardAsync(userId, cancellationToken)),
            logger,
            "Could not load lineup manager dashboard.");
    }

    [HttpPost("checkin")]
    public Task<IActionResult> CheckInDriver(
        [FromBody] CheckInDriverRequest request,
        CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.CheckInDriverToLineupAsync(userId, request, cancellationToken)),
            logger,
            "Could not check in driver.");
    }

    [HttpDelete("{lineupId:long}")]
    public Task<IActionResult> RemoveDriver(long lineupId, CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.RemoveDriverFromLineupAsync(userId, lineupId, cancellationToken)),
            logger,
            "Could not remove driver from lineup.");
    }
}
