using BusTicket.Data.Entities;
using BusTicketBooking.API.DTOs;
using BusTicketBooking.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicketBooking.API.Controllers;

[ApiController]
[Route("api/driver")]
[Authorize(Roles = UserRoles.Driver)]
public sealed class MobileDriverController(
    IMobileBookingService bookingService,
    ILogger<MobileDriverController> logger) : ControllerBase
{
    [HttpGet("dashboard")]
    public Task<IActionResult> GetDashboard(CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.GetDriverDashboardAsync(userId, cancellationToken)),
            logger,
            "Could not load the driver dashboard.");
    }

    [HttpPost("trips")]
    public Task<IActionResult> CreateTrip(
        [FromBody] CreateTripRequest request,
        CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () =>
            {
                var created = await bookingService.CreateTripAsync(userId, request, cancellationToken);
                return Created($"/api/driver/trips/{created.TripId}", created);
            },
            logger,
            "Could not save the trip.");
    }

    [HttpDelete("trips/{tripId:long}")]
    public Task<IActionResult> DeleteTrip(long tripId, CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () =>
            {
                await bookingService.DeleteTripAsync(userId, tripId, cancellationToken);
                return NoContent();
            },
            logger,
            "Could not delete the trip.");
    }

    [HttpPost("tickets/verify")]
    public Task<IActionResult> VerifyTicket(
        [FromBody] VerifyTicketMobileRequest request,
        CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.VerifyTicketAsync(userId, request, cancellationToken)),
            logger,
            "Could not verify the ticket.");
    }

    [HttpPatch("trips/{tripId:long}/status")]
    public Task<IActionResult> UpdateTripStatus(
        long tripId,
        [FromBody] UpdateTripStatusMobileRequest request,
        CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.UpdateTripStatusAsync(userId, tripId, request, cancellationToken)),
            logger,
            "Could not update trip status.");
    }
}
