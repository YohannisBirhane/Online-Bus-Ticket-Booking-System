using System.Security.Claims;
using BusTicketBooking.API.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;

namespace BusTicketBooking.API.Controllers;

internal static class MobileControllerHelpers
{
    public static bool TryGetUserId(ClaimsPrincipal principal, out Guid userId)
    {
        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out userId);
    }

    public static string GetRole(ClaimsPrincipal principal) =>
        principal.FindFirstValue(ClaimTypes.Role) ?? string.Empty;

    public static IActionResult UnauthorizedSession(this ControllerBase controller) =>
        controller.Unauthorized(new { message = "Session expired or invalid. Please sign in again." });

    public static async Task<IActionResult> ExecuteMobileAsync(
        this ControllerBase controller,
        Func<Task<IActionResult>> action,
        ILogger logger,
        string sqlErrorMessage)
    {
        try
        {
            return await action();
        }
        catch (ArgumentException exception)
        {
            return controller.BadRequest(new { message = exception.Message });
        }
        catch (BookingNotFoundException exception)
        {
            return controller.NotFound(new { message = exception.Message });
        }
        catch (BookingConflictException exception)
        {
            return controller.Conflict(new { message = exception.Message });
        }
        catch (BookingForbiddenException exception)
        {
            return controller.StatusCode(StatusCodes.Status403Forbidden, new { message = exception.Message });
        }
        catch (InvalidOperationException exception)
        {
            logger.LogWarning(exception, "External gateway or configuration operation failed.");
            return controller.StatusCode(StatusCodes.Status502BadGateway, new { message = exception.Message });
        }
        catch (SqlException exception)
        {
            logger.LogError(exception, sqlErrorMessage);
            return controller.StatusCode(StatusCodes.Status503ServiceUnavailable, new { message = sqlErrorMessage });
        }
    }
}
