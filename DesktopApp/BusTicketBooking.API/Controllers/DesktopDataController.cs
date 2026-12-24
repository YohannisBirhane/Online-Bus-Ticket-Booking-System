using System.Security.Claims;
using BusTicket.Data.Entities;
using BusTicketBooking.API.DTOs;
using BusTicketBooking.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicketBooking.API.Controllers;

[ApiController]
[Route("api/desktop")]
[Authorize(Roles = "Administrator,Ticket Officer")]
public sealed class DesktopDataController(
    IDesktopDataService dataService,
    IUserService userService) : ControllerBase
{
    [HttpGet("buses")]
    public async Task<ActionResult<IReadOnlyList<BusRecordDto>>> GetBuses(CancellationToken cancellationToken) =>
        Ok(await dataService.GetBusesAsync(cancellationToken));

    [HttpPost("buses")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> CreateBus(BusRecordDto dto, CancellationToken cancellationToken) =>
        ToResult(await dataService.CreateBusAsync(dto, cancellationToken));

    [HttpPut("buses/{code}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> UpdateBus(string code, BusRecordDto dto, CancellationToken cancellationToken) =>
        ToResult(await dataService.UpdateBusAsync(code, dto, cancellationToken));

    [HttpDelete("buses/{code}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> DeleteBus(string code, CancellationToken cancellationToken) =>
        ToResult(await dataService.DeleteBusAsync(code, cancellationToken));

    [HttpGet("routes")]
    public async Task<ActionResult<IReadOnlyList<RouteRecordDto>>> GetRoutes(CancellationToken cancellationToken) =>
        Ok(await dataService.GetRoutesAsync(cancellationToken));

    [HttpPost("routes")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> CreateRoute(RouteRecordDto dto, CancellationToken cancellationToken) =>
        ToResult(await dataService.CreateRouteAsync(dto, cancellationToken));

    [HttpPut("routes/{code}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> UpdateRoute(string code, RouteRecordDto dto, CancellationToken cancellationToken) =>
        ToResult(await dataService.UpdateRouteAsync(code, dto, cancellationToken));

    [HttpDelete("routes/{code}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> DeleteRoute(string code, CancellationToken cancellationToken) =>
        ToResult(await dataService.DeleteRouteAsync(code, cancellationToken));

    [HttpGet("trips")]
    public async Task<ActionResult<IReadOnlyList<TripRecordDto>>> GetTrips(CancellationToken cancellationToken) =>
        Ok(await dataService.GetTripsAsync(cancellationToken));

    [HttpPost("passengers")]
    public async Task<IActionResult> CreatePassenger(
        CreatePassengerRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await userService.CreatePassengerAsync(request);
        return result.Success
            ? CreatedAtAction(nameof(GetPassenger), new { id = result.Data!.Id }, result.Data)
            : StatusCode(result.StatusCode, new { message = result.Message });
    }

    [HttpGet("passengers/{id}")]
    public async Task<IActionResult> GetPassenger(string id, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await userService.GetPassengerAsync(id);
        return result.Success
            ? Ok(result.Data)
            : StatusCode(result.StatusCode, new { message = result.Message });
    }

    [HttpPut("passengers/{id}")]
    public async Task<IActionResult> UpdatePassenger(
        string id,
        UpdatePassengerRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await userService.UpdatePassengerAsync(id, request);
        return result.Success
            ? Ok(result.Data)
            : StatusCode(result.StatusCode, new { message = result.Message });
    }

    [HttpPost("trips")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> CreateTrip(TripRecordDto dto, CancellationToken cancellationToken) =>
        ToResult(await dataService.CreateTripAsync(
            dto,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            cancellationToken));

    [HttpPut("trips/{code}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> UpdateTrip(string code, TripRecordDto dto, CancellationToken cancellationToken) =>
        ToResult(await dataService.UpdateTripAsync(code, dto, cancellationToken));

    [HttpPatch("trips/{code}/status")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> UpdateTripStatus(string code, [FromBody] string status, CancellationToken cancellationToken) =>
        ToResult(await dataService.UpdateTripStatusAsync(code, status, cancellationToken));

    [HttpDelete("trips/{code}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> DeleteTrip(string code, CancellationToken cancellationToken) =>
        ToResult(await dataService.DeleteTripAsync(code, cancellationToken));

    [HttpGet("bookings")]
    public async Task<ActionResult<IReadOnlyList<BookingRecordDto>>> GetBookings(CancellationToken cancellationToken) =>
        Ok(await dataService.GetBookingsAsync(cancellationToken));

    [HttpGet("bookings/booked-seats")]
    public async Task<ActionResult<IReadOnlySet<int>>> GetBookedSeats(
        [FromQuery] string tripCode,
        [FromQuery] string? excludeBookingCode,
        CancellationToken cancellationToken) =>
        Ok(await dataService.GetBookedSeatsAsync(tripCode, excludeBookingCode, cancellationToken));

    [HttpPost("bookings")]
    public async Task<IActionResult> CreateBooking(BookingRecordDto dto, CancellationToken cancellationToken) =>
        ToResult(await dataService.CreateBookingAsync(dto, cancellationToken));

    [HttpPut("bookings/{code}")]
    public async Task<IActionResult> UpdateBooking(string code, BookingRecordDto dto, CancellationToken cancellationToken) =>
        ToResult(await dataService.UpdateBookingAsync(code, dto, cancellationToken));

    [HttpPatch("bookings/{code}/cancel")]
    public async Task<IActionResult> CancelBooking(string code, CancellationToken cancellationToken) =>
        ToResult(await dataService.CancelBookingAsync(code, cancellationToken));

    [HttpDelete("bookings/{code}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> DeleteBooking(string code, CancellationToken cancellationToken) =>
        ToResult(await dataService.DeleteBookingAsync(code, cancellationToken));

    [HttpGet("tickets")]
    public async Task<ActionResult<IReadOnlyList<TicketRecordDto>>> GetTickets(CancellationToken cancellationToken)
    {
        if (!TryGetOfficerScope(out var officerUserId)) return Unauthorized();
        return Ok(await dataService.GetTicketsAsync(officerUserId, cancellationToken));
    }

    [HttpPost("tickets")]
    public async Task<IActionResult> CreateTicket(TicketRecordDto dto, CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId)) return Unauthorized();
        return ToResult(await dataService.CreateTicketAsync(dto, userId, cancellationToken));
    }

    [HttpPut("tickets/{code}")]
    public async Task<IActionResult> UpdateTicket(string code, TicketRecordDto dto, CancellationToken cancellationToken)
    {
        if (!TryGetOfficerScope(out var officerUserId)) return Unauthorized();
        return ToResult(await dataService.UpdateTicketAsync(code, dto, officerUserId, cancellationToken));
    }

    [HttpPost("tickets/verify")]
    public async Task<IActionResult> VerifyTicket(VerifyTicketRequest request, CancellationToken cancellationToken) =>
        ToResult(await dataService.VerifyTicketAsync(
            request,
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            cancellationToken));

    [HttpPatch("tickets/{code}/cancel")]
    public async Task<IActionResult> CancelTicket(string code, CancellationToken cancellationToken)
    {
        if (!TryGetOfficerScope(out var officerUserId)) return Unauthorized();
        return ToResult(await dataService.CancelTicketAsync(code, officerUserId, cancellationToken));
    }

    [HttpDelete("tickets/{code}")]
    [Authorize(Roles = "Administrator")]
    public async Task<IActionResult> DeleteTicket(string code, CancellationToken cancellationToken) =>
        ToResult(await dataService.DeleteTicketAsync(code, cancellationToken));

    [HttpGet("payments")]
    public async Task<ActionResult<IReadOnlyList<PaymentRecordDto>>> GetPayments(CancellationToken cancellationToken)
    {
        if (!TryGetOfficerScope(out var officerUserId)) return Unauthorized();
        return Ok(await dataService.GetPaymentsAsync(officerUserId, cancellationToken));
    }

    [HttpPost("payments")]
    public async Task<IActionResult> CreatePayment(PaymentRecordDto dto, CancellationToken cancellationToken)
    {
        if (!TryGetCurrentUserId(out var userId)) return Unauthorized();
        return ToResult(await dataService.CreatePaymentAsync(dto, userId, cancellationToken));
    }

    [HttpPatch("payments/{receiptNumber}/refund")]
    public async Task<IActionResult> RefundPayment(
        string receiptNumber,
        [FromBody] string notes,
        CancellationToken cancellationToken)
    {
        if (!TryGetOfficerScope(out var officerUserId)) return Unauthorized();
        return ToResult(await dataService.RefundPaymentAsync(receiptNumber, notes, officerUserId, cancellationToken));
    }

    [HttpGet("inquiries")]
    public async Task<ActionResult<IReadOnlyList<CustomerInquiryDto>>> GetInquiries(CancellationToken cancellationToken) =>
        Ok(await dataService.GetInquiriesAsync(cancellationToken));

    [HttpGet("policies")]
    public async Task<ActionResult<OperationalPoliciesDto>> GetPolicies(CancellationToken cancellationToken) =>
        Ok(await dataService.GetOperationalPoliciesAsync(cancellationToken));

    [HttpPost("inquiries")]
    public async Task<IActionResult> CreateInquiry(CustomerInquiryDto dto, CancellationToken cancellationToken) =>
        ToResult(await dataService.CreateInquiryAsync(dto, cancellationToken));

    [HttpPatch("inquiries/{code}/resolve")]
    public async Task<IActionResult> ResolveInquiry(
        string code,
        [FromBody] string resolution,
        CancellationToken cancellationToken) =>
        ToResult(await dataService.ResolveInquiryAsync(code, resolution, cancellationToken));

    private IActionResult ToResult<T>(ServiceResult<T> result)
    {
        if (!result.Success)
        {
            return StatusCode(result.StatusCode, new { message = result.Message });
        }

        return result.StatusCode switch
        {
            StatusCodes.Status204NoContent => NoContent(),
            StatusCodes.Status201Created => StatusCode(StatusCodes.Status201Created, result.Data),
            _ => Ok(result.Data)
        };
    }

    private bool TryGetOfficerScope(out Guid? officerUserId)
    {
        officerUserId = null;
        if (!User.IsInRole(UserRoles.TicketOfficer)) return true;
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return false;
        officerUserId = id;
        return true;
    }

    private bool TryGetCurrentUserId(out Guid? userId)
    {
        if (Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            userId = id;
            return true;
        }

        userId = null;
        return false;
    }
}
