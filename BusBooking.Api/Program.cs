using BusBooking.Api.Contracts;
using BusBooking.Api.Services;
using BusBooking.Api.Validation;
using Microsoft.Data.SqlClient;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("BusTicketDatabase")
    ?? throw new InvalidOperationException("Connection string 'BusTicketDatabase' is not configured.");

builder.Services.AddSingleton(serviceProvider =>
    new PassengerSignUpService(
        connectionString,
        serviceProvider.GetRequiredService<ILogger<PassengerSignUpService>>()));
builder.Services.AddSingleton(serviceProvider =>
    new MobileBookingService(
        connectionString,
        serviceProvider.GetRequiredService<ILogger<MobileBookingService>>()));
builder.Services.AddSingleton(serviceProvider =>
    new DemoDataSeeder(
        connectionString,
        serviceProvider.GetRequiredService<ILogger<DemoDataSeeder>>()));
builder.Services.AddSingleton<UserSessionStore>();
builder.Services.AddHostedService<TripReminderBackgroundService>();

var app = builder.Build();
await new DatabaseBootstrapper(connectionString).InitializeAsync(CancellationToken.None);
var signUpService = app.Services.GetRequiredService<PassengerSignUpService>();
await signUpService.EnsurePassengerRoleAsync(CancellationToken.None);
var demoPassword = Environment.GetEnvironmentVariable("BUSBOOKING_DEMO_PASSWORD") ?? "Password123!";
if (!string.IsNullOrWhiteSpace(demoPassword))
{
    await app.Services.GetRequiredService<DemoDataSeeder>()
        .SeedAsync(demoPassword, CancellationToken.None);
}
var mobileBookingService = app.Services.GetRequiredService<MobileBookingService>();
var sessions = app.Services.GetRequiredService<UserSessionStore>();

app.MapGet("/health", async (CancellationToken cancellationToken) =>
{
    try
    {
        await signUpService.CheckDatabaseAsync(cancellationToken);
        return Results.Ok(new { status = "ok", database = "connected" });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Database health check failed.");
        return Results.Json(
            new { status = "error", message = "The database is unavailable." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/auth/signup", async (
    PassengerSignUpRequest request,
    CancellationToken cancellationToken) =>
{
    var validationMessage = PassengerSignUpValidation.Validate(request);
    if (validationMessage is not null)
    {
        return Results.BadRequest(new SignUpResponse(false, validationMessage, null));
    }

    try
    {
        var createdId = await signUpService.RegisterPassengerAsync(
            request.FullName!.Trim(),
            request.Email!.Trim().ToLowerInvariant(),
            request.Password!,
            PassengerSignUpValidation.NormalizePhone(request.PhoneNumber),
            cancellationToken);

        return Results.Json(
            new SignUpResponse(true, "Your passenger account is ready.", createdId),
            statusCode: StatusCodes.Status201Created);
    }
    catch (DuplicateEmailException)
    {
        return Results.Conflict(
            new SignUpResponse(false, "An account with this email already exists.", null));
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not save a passenger signup.");
        return Results.Json(
            new SignUpResponse(false, "The database could not save your account. Please try again.", null),
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/auth/login", async (
    LoginRequest request,
    CancellationToken cancellationToken) =>
{
    try
    {
        var user = await mobileBookingService.AuthenticateAsync(
            request.Email,
            request.Password,
            cancellationToken);
        if (user is null)
        {
            return Results.Json(
                new { message = "Invalid email or password. Please check your login credentials." },
                statusCode: StatusCodes.Status401Unauthorized);
        }

        var session = sessions.Create(
            user.UserId,
            user.Email,
            user.FullName,
            user.PhoneNumber,
            user.RoleName);
        return Results.Ok(new LoginResponse(
            true,
            "Signed in.",
            session.AccessToken,
            session.ExpiresAt,
            session.UserId.ToString(),
            session.FullName,
            session.Email,
            session.PhoneNumber,
            session.RoleName));
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not authenticate a mobile account.");
        return Results.Json(
            new { message = "The account service is unavailable. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/driver/dashboard", async (
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Driver"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    try
    {
        return Results.Ok(await mobileBookingService.GetDriverDashboardAsync(
            session.UserId,
            cancellationToken));
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load a driver dashboard.");
        return Results.Json(new { message = "The driver dashboard is unavailable." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/driver/trips", async (
    CreateTripRequest request,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Driver"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    try
    {
        var trip = await mobileBookingService.CreateTripAsync(
            session.UserId,
            request,
            cancellationToken);
        return Results.Created($"/api/driver/trips/{trip.TripId}", trip);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { message = exception.Message });
    }
    catch (BookingConflictException exception)
    {
        return Results.Conflict(new { message = exception.Message });
    }
    catch (BookingNotFoundException exception)
    {
        return Results.Conflict(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not create a driver trip.");
        return Results.Json(new { message = "The trip could not be saved." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapDelete("/api/driver/trips/{tripId}", async (
    string tripId,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Driver"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    if (!long.TryParse(tripId, out var parsedTripId))
    {
        return Results.BadRequest(new { message = "Invalid trip ID format." });
    }

    try
    {
        await mobileBookingService.DeleteTripAsync(session.UserId, parsedTripId, cancellationToken);
        return Results.NoContent();
    }
    catch (BookingConflictException exception)
    {
        return Results.Conflict(new { message = exception.Message });
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not cancel driver trip {TripId}.", tripId);
        return Results.Json(new { message = "The trip could not be cancelled." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/passenger/trips", async (
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Passenger"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    try
    {
        return Results.Ok(await mobileBookingService.GetPassengerTripsAsync(cancellationToken));
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load active passenger trips.");
        return Results.Json(new { message = "Active trips are unavailable." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/passenger/trips/{tripId}/reservations", async (
    string tripId,
    ReserveSeatRequest request,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Passenger"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    if (!long.TryParse(tripId, out var parsedTripId))
    {
        return Results.BadRequest(new { message = "Invalid trip ID format." });
    }

    try
    {
        var reservation = await mobileBookingService.ReserveSeatAsync(
            session.UserId,
            parsedTripId,
            request.SeatNumber,
            cancellationToken);
        return Results.Created(
            $"/api/passenger/reservations/{reservation.ReservationId}",
            reservation);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { message = exception.Message });
    }
    catch (BookingConflictException exception)
    {
        return Results.Conflict(new { message = exception.Message });
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not reserve a seat for trip {TripId}.", tripId);
        return Results.Json(new { message = "The seat could not be reserved." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/passenger/trips/{tripId}/reservations/batch", async (
    string tripId,
    ReserveSeatsBatchRequest request,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Passenger"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    if (!long.TryParse(tripId, out var parsedTripId))
    {
        return Results.BadRequest(new { message = "Invalid trip ID format." });
    }

    try
    {
        var batchResponse = await mobileBookingService.ReserveSeatsBatchAsync(
            session.UserId,
            parsedTripId,
            request.SeatNumbers,
            cancellationToken);
        return Results.Created($"/api/passenger/trips/{tripId}/reservations/batch", batchResponse);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { message = exception.Message });
    }
    catch (BookingConflictException exception)
    {
        return Results.Conflict(new { message = exception.Message });
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not reserve seats batch for trip {TripId}.", tripId);
        return Results.Json(new { message = "The seats could not be reserved." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/passenger/reservations/{reservationId}/simulate-payment", async (
    string reservationId,
    SimulatePaymentRequest request,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Passenger"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    if (!long.TryParse(reservationId, out var parsedReservationId))
    {
        return Results.BadRequest(new { message = "Invalid reservation ID format." });
    }

    try
    {
        var reservation = await mobileBookingService.SimulatePaymentAsync(
            session.UserId,
            parsedReservationId,
            request.Succeeded,
            cancellationToken);
        return reservation.Status == "Expired"
            ? Results.Conflict(reservation)
            : Results.Ok(reservation);
    }
    catch (BookingConflictException exception)
    {
        return Results.Conflict(new { message = exception.Message });
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not complete demo payment for reservation {ReservationId}.",
            reservationId);
        return Results.Json(new { message = "The simulated payment could not be processed." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/passenger/reservations/batch/simulate-payment", async (
    BatchSimulatePaymentRequest request,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Passenger"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    try
    {
        var batchResponse = await mobileBookingService.SimulatePaymentBatchAsync(
            session.UserId,
            request.ReservationIds,
            request.Succeeded,
            cancellationToken);
        return Results.Ok(batchResponse);
    }
    catch (BookingConflictException exception)
    {
        return Results.Conflict(new { message = exception.Message });
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not complete batch demo payment.");
        return Results.Json(new { message = "The simulated batch payment could not be processed." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/passenger/tickets", async (
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Passenger"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    try
    {
        return Results.Ok(await mobileBookingService.GetPassengerTicketsAsync(
            session.UserId,
            cancellationToken));
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load passenger tickets.");
        return Results.Json(new { message = "Tickets are unavailable." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapDelete("/api/passenger/tickets/{ticketId}", async (
    string ticketId,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Passenger"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    if (!long.TryParse(ticketId, out var parsedTicketId))
    {
        return Results.BadRequest(new { message = "Invalid ticket ID format." });
    }

    try
    {
        await mobileBookingService.DeletePassengerTicketAsync(
            session.UserId,
            parsedTicketId,
            cancellationToken);
        return Results.NoContent();
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not cancel ticket {TicketId}.", ticketId);
        return Results.Json(new { message = "The ticket could not be cancelled." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/profile", async (
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Driver") &&
        !ApiAuthorization.HasRole(session, "Passenger") &&
        !ApiAuthorization.HasRole(session, "LineupManager"))
    {
        return Results.Forbid();
    }

    try
    {
        return Results.Ok(await mobileBookingService.GetUserProfileAsync(
            session.UserId,
            cancellationToken));
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load a user profile.");
        return Results.Json(new { message = "The profile is unavailable." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPut("/api/profile", async (
    ProfileUpdateRequest request,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Driver") &&
        !ApiAuthorization.HasRole(session, "Passenger") &&
        !ApiAuthorization.HasRole(session, "LineupManager"))
    {
        return Results.Forbid();
    }

    try
    {
        return Results.Ok(await mobileBookingService.UpdateProfileAsync(
            session.UserId,
            request,
            cancellationToken));
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { message = exception.Message });
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not update a user profile.");
        return Results.Json(new { message = "The profile could not be updated." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPut("/api/profile/password", async (
    ChangePasswordRequest request,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Driver") &&
        !ApiAuthorization.HasRole(session, "Passenger") &&
        !ApiAuthorization.HasRole(session, "LineupManager"))
    {
        return Results.Forbid();
    }

    try
    {
        await mobileBookingService.ChangePasswordAsync(
            session.UserId,
            request,
            cancellationToken);
        return Results.Ok(new { message = "Password changed successfully." });
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { message = exception.Message });
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not update user password.");
        return Results.Json(new { message = "The password could not be updated." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/routes", async (
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    try
    {
        return Results.Ok(await mobileBookingService.GetRoutesAsync(cancellationToken));
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load routes.");
        return Results.Json(new { message = "Routes are unavailable." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/lineup/dashboard", async (
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "LineupManager"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    try
    {
        return Results.Ok(await mobileBookingService.GetLineupManagerDashboardAsync(session.UserId, cancellationToken));
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load lineup manager dashboard.");
        return Results.Json(new { message = "The lineup dashboard is unavailable." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/lineup/checkin", async (
    CheckInDriverRequest request,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "LineupManager"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    try
    {
        return Results.Ok(await mobileBookingService.CheckInDriverToLineupAsync(session.UserId, request, cancellationToken));
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { message = exception.Message });
    }
    catch (BookingConflictException exception)
    {
        return Results.Conflict(new { message = exception.Message });
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not check in driver to lineup.");
        return Results.Json(new { message = "Could not add driver to lineup." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapDelete("/api/lineup/{lineupId}", async (
    string lineupId,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "LineupManager"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    if (!long.TryParse(lineupId, out var parsedLineupId))
    {
        return Results.BadRequest(new { message = "Invalid lineup ID format." });
    }

    try
    {
        return Results.Ok(await mobileBookingService.RemoveDriverFromLineupAsync(session.UserId, parsedLineupId, cancellationToken));
    }
    catch (BookingConflictException exception)
    {
        return Results.Conflict(new { message = exception.Message });
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not remove lineup entry {LineupId}.", lineupId);
        return Results.Json(new { message = "Could not remove driver from lineup." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/notifications", async (
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    try
    {
        return Results.Ok(await mobileBookingService.GetNotificationsAsync(session.UserId, cancellationToken));
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load notifications.");
        return Results.Json(new { message = "Notifications are unavailable." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPut("/api/notifications/{notificationId}/read", async (
    string notificationId,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!long.TryParse(notificationId, out var parsedId))
    {
        return Results.BadRequest(new { message = "Invalid notification ID." });
    }

    try
    {
        await mobileBookingService.MarkNotificationReadAsync(session.UserId, parsedId, cancellationToken);
        return Results.NoContent();
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not mark notification read.");
        return Results.Json(new { message = "Could not update notification." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPut("/api/notifications/read-all", async (
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    try
    {
        await mobileBookingService.MarkAllNotificationsReadAsync(session.UserId, cancellationToken);
        return Results.NoContent();
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not mark all notifications read.");
        return Results.Json(new { message = "Could not update notifications." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapDelete("/api/notifications/{notificationId}", async (
    string notificationId,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!long.TryParse(notificationId, out var parsedId))
    {
        return Results.BadRequest(new { message = "Invalid notification ID." });
    }

    try
    {
        await mobileBookingService.DeleteNotificationAsync(session.UserId, parsedId, cancellationToken);
        return Results.NoContent();
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not delete notification.");
        return Results.Json(new { message = "Could not delete notification." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapDelete("/api/notifications", async (
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    try
    {
        await mobileBookingService.DeleteAllNotificationsAsync(session.UserId, cancellationToken);
        return Results.NoContent();
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not clear notifications.");
        return Results.Json(new { message = "Could not delete notifications." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/feedback", async (
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Passenger") &&
        !ApiAuthorization.HasRole(session, "Driver"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    try
    {
        return Results.Ok(await mobileBookingService.GetFeedbackBoardAsync(session.UserId, cancellationToken));
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load feedback board.");
        return Results.Json(new { message = "Feedback board is unavailable." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/feedback", async (
    SendFeedbackRequest request,
    HttpContext context,
    CancellationToken cancellationToken) =>
{
    var session = ApiAuthorization.GetSession(context, sessions);
    if (session is null)
    {
        return Results.Json(new { message = "Session expired or invalid. Please sign in again." }, statusCode: StatusCodes.Status401Unauthorized);
    }

    if (!ApiAuthorization.HasRole(session, "Passenger") &&
        !ApiAuthorization.HasRole(session, "Driver"))
    {
        return Results.StatusCode(StatusCodes.Status403Forbidden);
    }

    try
    {
        var item = await mobileBookingService.SendFeedbackAsync(session.UserId, session.RoleName, request, cancellationToken);
        return Results.Created($"/api/feedback/{item.FeedbackId}", item);
    }
    catch (ArgumentException exception)
    {
        return Results.BadRequest(new { message = exception.Message });
    }
    catch (BookingNotFoundException exception)
    {
        return Results.NotFound(new { message = exception.Message });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not save feedback.");
        return Results.Json(new { message = "Could not send feedback." }, statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.Logger.LogInformation("Bus booking API listening on http://0.0.0.0:5000.");
app.Run("http://0.0.0.0:5000");
