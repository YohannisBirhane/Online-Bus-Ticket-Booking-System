using BusTicket.Data.Entities;
using BusTicketBooking.API.DTOs;
using BusTicketBooking.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicketBooking.API.Controllers;

[ApiController]
[Authorize]
public sealed class NotificationsFeedbackController(
    IMobileBookingService bookingService,
    ILogger<NotificationsFeedbackController> logger) : ControllerBase
{
    [HttpGet("api/notifications")]
    public Task<IActionResult> GetNotifications(CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.GetNotificationsAsync(userId, cancellationToken)),
            logger,
            "Could not load notifications.");
    }

    [HttpPut("api/notifications/{notificationId:long}/read")]
    public Task<IActionResult> MarkNotificationRead(long notificationId, CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () =>
            {
                await bookingService.MarkNotificationReadAsync(userId, notificationId, cancellationToken);
                return NoContent();
            },
            logger,
            "Could not mark notification as read.");
    }

    [HttpPut("api/notifications/read-all")]
    public Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () =>
            {
                await bookingService.MarkAllNotificationsReadAsync(userId, cancellationToken);
                return NoContent();
            },
            logger,
            "Could not mark notifications as read.");
    }

    [HttpDelete("api/notifications/{notificationId:long}")]
    public Task<IActionResult> DeleteNotification(long notificationId, CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () =>
            {
                await bookingService.DeleteNotificationAsync(userId, notificationId, cancellationToken);
                return NoContent();
            },
            logger,
            "Could not delete notification.");
    }

    [HttpDelete("api/notifications")]
    public Task<IActionResult> DeleteAllNotifications(CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () =>
            {
                await bookingService.DeleteAllNotificationsAsync(userId, cancellationToken);
                return NoContent();
            },
            logger,
            "Could not delete notifications.");
    }

    [HttpGet("api/feedback")]
    [Authorize(Roles = $"{UserRoles.Passenger},{UserRoles.Driver}")]
    public Task<IActionResult> GetFeedback(CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.GetFeedbackBoardAsync(userId, cancellationToken)),
            logger,
            "Could not load feedback.");
    }

    [HttpPost("api/feedback")]
    [Authorize(Roles = $"{UserRoles.Passenger},{UserRoles.Driver}")]
    public Task<IActionResult> SendFeedback(
        [FromBody] SendFeedbackRequest request,
        CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        var role = MobileControllerHelpers.GetRole(User);
        return this.ExecuteMobileAsync(
            async () =>
            {
                var item = await bookingService.SendFeedbackAsync(userId, role, request, cancellationToken);
                return Created($"/api/feedback/{item.FeedbackId}", item);
            },
            logger,
            "Could not send feedback.");
    }
}
