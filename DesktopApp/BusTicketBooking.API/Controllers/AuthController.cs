using System.Security.Claims;
using BusTicketBooking.API.DTOs;
using BusTicketBooking.API.Services;
using BusTicketBooking.API.Validation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicketBooking.API.Controllers;

/// <summary>
/// Compatibility endpoints (/api/auth/*) for MobileApp and Desktop clients, delegating to [IUserService].
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class AuthController(IUserService userService) : ControllerBase
{
    [HttpPost("signup")]
    [AllowAnonymous]
    public async Task<ActionResult<SignUpResponse>> SignUp(
        [FromBody] PassengerSignUpRequest request,
        CancellationToken cancellationToken)
    {
        var validationMessage = PassengerSignUpValidation.Validate(request);
        if (validationMessage is not null)
        {
            return BadRequest(new SignUpResponse(false, validationMessage, null));
        }

        var result = await userService.RegisterMobilePassengerAsync(request, cancellationToken);
        return StatusCode(result.StatusCode, result.Data);
    }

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

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<ActionResult<BasicApiResponse>> ForgotPassword(
        [FromBody] ForgotPasswordDto dto,
        CancellationToken cancellationToken)
    {
        var result = await userService.RequestPasswordResetAsync(dto, cancellationToken);
        return StatusCode(result.StatusCode, result.Data);
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<ActionResult<BasicApiResponse>> ResetPasswordWithCode(
        [FromBody] ResetPasswordWithCodeDto dto,
        CancellationToken cancellationToken)
    {
        var result = await userService.ResetPasswordWithCodeAsync(dto, cancellationToken);
        return StatusCode(result.StatusCode, result.Data);
    }
}
