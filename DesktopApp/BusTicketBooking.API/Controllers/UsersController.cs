using System.Security.Claims;
using BusTicket.Data.Entities;
using BusTicketBooking.API.DTOs;
using BusTicketBooking.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicketBooking.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UsersController(IUserService userService) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponseDto>> Register([FromBody] RegisterDto dto)
    {
        var result = await userService.RegisterAsync(dto);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return StatusCode(StatusCodes.Status201Created, result);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResponseDto>> Login([FromBody] LoginDto dto)
    {
        var result = await userService.LoginAsync(dto);
        if (!result.Success)
        {
            return Unauthorized(result);
        }
        return Ok(result);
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

    [HttpGet("me")]
    [Authorize]
    public async Task<IActionResult> GetProfileDetails()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var result = await userService.GetProfileDetailsAsync(userId);
        return result.Success ? Ok(result.Data) : StatusCode(result.StatusCode, new { message = result.Message });
    }

    [HttpPut("me")]
    [Authorize]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var result = await userService.UpdateProfileAsync(userId, dto);
        return result.Success ? Ok(result.Data) : StatusCode(result.StatusCode, new { message = result.Message });
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var result = await userService.ChangePasswordAsync(userId, dto);
        return StatusCode(result.StatusCode, new { message = result.Message });
    }

    [HttpGet]
    [Authorize(Roles = "Administrator,Ticket Officer")]
    public async Task<ActionResult<IReadOnlyList<AdminUserDto>>> GetAll(
        [FromQuery] string? role = null,
        [FromQuery] string? status = null,
        [FromQuery] string? search = null)
    {
        if (User.IsInRole(UserRoles.TicketOfficer))
        {
            role = UserRoles.Passenger;
        }

        return Ok(await userService.GetAllUsersAsync(role, status, search));
    }

    [HttpGet("summary")]
    [Authorize(Roles = "Administrator")]
    public async Task<ActionResult<UserSummaryDto>> GetSummary() =>
        Ok(await userService.GetSummaryAsync());

    [HttpGet("drivers/active")]
    [Authorize(Roles = "Administrator")]
    public async Task<ActionResult<IReadOnlyList<AdminUserDto>>> GetActiveDrivers() =>
        Ok(await userService.GetActiveDriversAsync());

    [HttpGet("{id}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> GetById(string id)
    {
        var result = await userService.GetByIdAsync(id);
        return result.Success ? Ok(result.Data) : StatusCode(result.StatusCode, new { message = result.Message });
    }

    [HttpPost]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Create([FromBody] CreateUserDto dto)
    {
        var result = await userService.CreateUserAsync(dto);
        if (!result.Success)
        {
            return StatusCode(result.StatusCode, new { message = result.Message });
        }
        return CreatedAtAction(nameof(GetById), new { id = result.Data!.UserCode }, result.Data);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Update(string id, [FromBody] UpdateUserDto dto)
    {
        var result = await userService.UpdateUserAsync(id, dto);
        return result.Success ? Ok(result.Data) : StatusCode(result.StatusCode, new { message = result.Message });
    }

    [HttpPatch("{id}/toggle-status")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> ToggleStatus(string id)
    {
        var currentAdminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await userService.ToggleStatusAsync(id, currentAdminId);
        return result.Success ? Ok(result.Data) : StatusCode(result.StatusCode, new { message = result.Message });
    }

    [HttpPost("{id}/reset-password")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> ResetPassword(string id, [FromBody] ResetPasswordDto dto)
    {
        var result = await userService.ResetPasswordAsync(id, dto);
        return StatusCode(result.StatusCode, new { message = result.Message });
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> Delete(string id)
    {
        var currentAdminId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await userService.DeleteUserAsync(id, currentAdminId);
        return result.Success ? NoContent() : StatusCode(result.StatusCode, new { message = result.Message });
    }
}
