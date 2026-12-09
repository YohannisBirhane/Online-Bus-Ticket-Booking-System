using System.Security.Claims;
using BusTicketBooking.API.DTOs;
using BusTicketBooking.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicketBooking.API.Controllers;

/// <summary>
/// Compatibility endpoints (/api/auth/*) for MobileApp clients, delegating to [IUserService].
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AuthController(IUserService userService) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginDto dto)
    {
        var result = await userService.LoginAsync(dto);
        return result.Success ? Ok(result) : Unauthorized(result);
    }

    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponseDto>> Register([FromBody] RegisterDto dto)
    {
        var result = await userService.RegisterAsync(dto);
        return result.Success
            ? StatusCode(StatusCodes.Status201Created, result)
            : BadRequest(result);
    }

    [HttpGet("profile")]
    [Authorize]
    public async Task<IActionResult> GetProfile()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var result = await userService.GetProfileAsync(userId);
        return result.Success ? Ok(result.Data) : StatusCode(result.StatusCode, new { message = result.Message });
    }

    [HttpPost("logout")]
    [Authorize]
    public IActionResult Logout() =>
        Ok(new { message = "Logged out successfully." });
}
