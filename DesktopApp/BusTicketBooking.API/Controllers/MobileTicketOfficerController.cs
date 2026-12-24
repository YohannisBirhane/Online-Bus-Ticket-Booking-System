using BusTicket.Data.Entities;
using BusTicketBooking.API.DTOs;
using BusTicketBooking.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicketBooking.API.Controllers;

[ApiController]
[Route("api/ticket-officer")]
[Authorize(Roles = UserRoles.TicketOfficer)]
public sealed class MobileTicketOfficerController(
    IMobileBookingService bookingService,
    ILogger<MobileTicketOfficerController> logger) : ControllerBase
{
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
}
