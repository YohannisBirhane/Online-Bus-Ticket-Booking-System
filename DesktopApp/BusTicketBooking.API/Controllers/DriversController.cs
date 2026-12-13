using BusTicket.Data.Entities;
using BusTicketBooking.API.DTOs;
using BusTicketBooking.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicketBooking.API.Controllers;

/// <summary>Administrator endpoints for managing Driver profiles and credentials.</summary>
[ApiController]
[Route("api/drivers")]
[Authorize(Roles = UserRoles.Administrator)]
[Tags("Drivers")]
public sealed class DriversController(IDriverManagementService driverService) : ControllerBase
{
    /// <summary>Returns drivers, optionally filtered by account status and search text.</summary>
    [HttpGet]
    [ProducesResponseType<IReadOnlyList<DriverResponse>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IReadOnlyList<DriverResponse>>> GetAll(
        [FromQuery] string? status,
        [FromQuery] string? search,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(status) &&
            !status.Equals("Active", StringComparison.OrdinalIgnoreCase) &&
            !status.Equals("Inactive", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid account status.",
                Detail = "Status must be Active or Inactive."
            });
        }

        return Ok(await driverService.GetAllAsync(status, search, cancellationToken));
    }

    /// <summary>Returns the profile and account details for one Driver.</summary>
    [HttpGet("{id:guid}")]
    [ProducesResponseType<DriverResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DriverResponse>> GetById(Guid id, CancellationToken cancellationToken)
    {
        var driver = await driverService.GetByIdAsync(id, cancellationToken);
        return driver is null
            ? NotFound(new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "Driver not found."
            })
            : Ok(driver);
    }

    /// <summary>Creates a Driver user account and its associated license profile.</summary>
    [HttpPost]
    [ProducesResponseType<DriverResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DriverResponse>> Create(
        [FromBody] CreateDriverRequest request,
        CancellationToken cancellationToken)
    {
        var result = await driverService.CreateAsync(request, cancellationToken);
        if (!result.Success || result.Data is null)
        {
            return ServiceProblem(result.StatusCode, result.Message);
        }

        return CreatedAtAction(nameof(GetById), new { id = result.Data.DriverId }, result.Data);
    }

    /// <summary>Updates a Driver's contact and driving-license information.</summary>
    [HttpPut("{id:guid}")]
    [ProducesResponseType<DriverResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<DriverResponse>> Update(
        Guid id,
        [FromBody] UpdateDriverRequest request,
        CancellationToken cancellationToken)
    {
        var result = await driverService.UpdateAsync(id, request, cancellationToken);
        if (!result.Success || result.Data is null)
        {
            return ServiceProblem(result.StatusCode, result.Message);
        }

        return Ok(result.Data);
    }

    /// <summary>Activates or deactivates a Driver account without deleting its records.</summary>
    [HttpPatch("{id:guid}/status")]
    [ProducesResponseType<DriverResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<DriverResponse>> UpdateStatus(
        Guid id,
        [FromBody] UpdateDriverStatusRequest request,
        CancellationToken cancellationToken)
    {
        var result = await driverService.UpdateStatusAsync(id, request, cancellationToken);
        if (!result.Success || result.Data is null)
        {
            return ServiceProblem(result.StatusCode, result.Message);
        }

        return Ok(result.Data);
    }

    /// <summary>Replaces a Driver's password using the existing authentication system.</summary>
    [HttpPost("{id:guid}/reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResetPassword(
        Guid id,
        [FromBody] ResetDriverPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var result = await driverService.ResetPasswordAsync(id, request, cancellationToken);
        return result.Success
            ? NoContent()
            : ServiceProblem(result.StatusCode, result.Message);
    }

    private ObjectResult ServiceProblem(int statusCode, string message) =>
        Problem(statusCode: statusCode, title: message, detail: message);
}
