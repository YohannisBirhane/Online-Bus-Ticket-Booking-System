using BusTicket.Data.Entities;
using BusTicketBooking.API.DTOs;
using BusTicketBooking.API.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace BusTicketBooking.API.Controllers;

[ApiController]
[Authorize]
public sealed class MobilePassengerController(
    IMobileBookingService bookingService,
    ILogger<MobilePassengerController> logger) : ControllerBase
{
    [HttpGet("api/routes")]
    public Task<IActionResult> GetRoutes(CancellationToken cancellationToken) =>
        this.ExecuteMobileAsync(
            async () => Ok(await bookingService.GetRoutesAsync(cancellationToken)),
            logger,
            "Could not load routes.");

    [HttpGet("api/passenger/trips")]
    [Authorize(Roles = UserRoles.Passenger)]
    public Task<IActionResult> GetTrips(CancellationToken cancellationToken) =>
        this.ExecuteMobileAsync(
            async () => Ok(await bookingService.GetPassengerTripsAsync(cancellationToken)),
            logger,
            "Could not load available trips.");

    [HttpPost("api/passenger/trips/{tripId:long}/reservations")]
    [Authorize(Roles = UserRoles.Passenger)]
    public Task<IActionResult> ReserveSeat(
        long tripId,
        [FromBody] ReserveSeatRequest request,
        CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () =>
            {
                var reservation = await bookingService.ReserveSeatAsync(userId, tripId, request.SeatNumber, cancellationToken);
                return Created($"/api/passenger/reservations/{reservation.ReservationId}", reservation);
            },
            logger,
            "Could not reserve the selected seat.");
    }

    [HttpPost("api/passenger/trips/{tripId:long}/reservations/batch")]
    [Authorize(Roles = UserRoles.Passenger)]
    public Task<IActionResult> ReserveSeatsBatch(
        long tripId,
        [FromBody] ReserveSeatsBatchRequest request,
        CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () =>
            {
                var batch = await bookingService.ReserveSeatsBatchAsync(userId, tripId, request.SeatNumbers, cancellationToken);
                return Created($"/api/passenger/trips/{tripId}/reservations", batch);
            },
            logger,
            "Could not reserve the selected seats.");
    }

    [HttpPost("api/passenger/reservations/{reservationId:long}/simulate-payment")]
    [Authorize(Roles = UserRoles.Passenger)]
    public Task<IActionResult> SimulatePayment(
        long reservationId,
        [FromBody] SimulatePaymentRequest request,
        CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.SimulatePaymentAsync(userId, reservationId, request.Succeeded, cancellationToken)),
            logger,
            "Could not process simulated payment.");
    }

    [HttpPost("api/passenger/reservations/batch/simulate-payment")]
    [Authorize(Roles = UserRoles.Passenger)]
    public Task<IActionResult> SimulatePaymentBatch(
        [FromBody] BatchSimulatePaymentRequest request,
        CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.SimulatePaymentBatchAsync(userId, request.ReservationIds, request.Succeeded, cancellationToken)),
            logger,
            "Could not process simulated payment.");
    }

    [HttpGet("api/passenger/payment-methods")]
    [Authorize(Roles = UserRoles.Passenger)]
    public Task<IActionResult> GetPaymentMethods(CancellationToken cancellationToken) =>
        this.ExecuteMobileAsync(
            async () => Ok(await bookingService.GetPassengerPaymentMethodsAsync(cancellationToken)),
            logger,
            "Could not load payment methods.");

    [HttpPost("api/passenger/payments/chapa/initialize")]
    [Authorize(Roles = UserRoles.Passenger)]
    public Task<IActionResult> InitializeChapaPayment(
        [FromBody] InitializeChapaPaymentRequest request,
        CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.InitializeChapaPaymentAsync(userId, request.ReservationIds, request.PaymentMethod, cancellationToken)),
            logger,
            "Could not start Chapa payment.");
    }

    [HttpPost("api/passenger/payments/chapa/verify")]
    [Authorize(Roles = UserRoles.Passenger)]
    public Task<IActionResult> VerifyChapaPayment(
        [FromBody] VerifyChapaPaymentRequest request,
        CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.VerifyChapaPaymentAsync(userId, request.TxRef, cancellationToken)),
            logger,
            "Could not verify Chapa payment.");
    }

    [HttpGet("api/passenger/tickets")]
    [Authorize(Roles = UserRoles.Passenger)]
    public Task<IActionResult> GetTickets(CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () => Ok(await bookingService.GetPassengerTicketsAsync(userId, cancellationToken)),
            logger,
            "Could not load your tickets.");
    }

    [HttpDelete("api/passenger/tickets/{ticketId:long}")]
    [Authorize(Roles = UserRoles.Passenger)]
    public Task<IActionResult> DeleteTicket(long ticketId, CancellationToken cancellationToken)
    {
        if (!MobileControllerHelpers.TryGetUserId(User, out var userId))
        {
            return Task.FromResult(this.UnauthorizedSession());
        }

        return this.ExecuteMobileAsync(
            async () =>
            {
                await bookingService.DeletePassengerTicketAsync(userId, ticketId, cancellationToken);
                return NoContent();
            },
            logger,
            "Could not cancel that ticket.");
    }
}
