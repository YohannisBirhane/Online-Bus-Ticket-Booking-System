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
builder.Services.AddSingleton(new UserAccountService(connectionString));
builder.Services.AddSingleton(new ProfileService(connectionString));
builder.Services.AddSingleton(new DriverOperationsService(connectionString));
builder.Services.AddSingleton(new PassengerBookingService(connectionString));
builder.Services.AddSingleton(new NotificationsAndFeedbackService(connectionString));

var app = builder.Build();
var signUpService = app.Services.GetRequiredService<PassengerSignUpService>();
var userAccountService = app.Services.GetRequiredService<UserAccountService>();
var profileService = app.Services.GetRequiredService<ProfileService>();
var driverOperationsService = app.Services.GetRequiredService<DriverOperationsService>();
var passengerBookingService = app.Services.GetRequiredService<PassengerBookingService>();
var extrasService = app.Services.GetRequiredService<NotificationsAndFeedbackService>();

await signUpService.EnsurePassengerRoleAsync(CancellationToken.None);
await extrasService.EnsureSchemaUpgradesAsync(CancellationToken.None);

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

app.MapPost("/api/auth/login", async (
    LoginRequest request,
    CancellationToken cancellationToken) =>
{
    if (string.IsNullOrWhiteSpace(request.Email) ||
        string.IsNullOrEmpty(request.Password) ||
        (request.RoleName != "Passenger" && request.RoleName != "Driver"))
    {
        return Results.BadRequest(
            new LoginResponse(false, "Choose Passenger or Driver and enter your email and password.", null, null, null));
    }

    try
    {
        var user = await userAccountService.AuthenticateAsync(
            request.Email.Trim(),
            request.Password,
            request.RoleName,
            cancellationToken);

        return user is null
            ? Results.Json(
                new LoginResponse(false, "Email or password is incorrect.", null, null, null),
                statusCode: StatusCodes.Status401Unauthorized)
            : Results.Ok(user);
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not authenticate a user.");
        return Results.Json(
            new LoginResponse(false, "The database is unavailable. Please try again.", null, null, null),
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/users/{userId:guid}/profile", async (
    Guid userId,
    CancellationToken cancellationToken) =>
{
    try
    {
        var profile = await profileService.GetAsync(userId, cancellationToken);
        return profile is null ? Results.NotFound() : Results.Ok(profile);
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load a user profile.");
        return Results.Json(
            new { message = "The database is unavailable. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPut("/api/users/{userId:guid}/profile", async (
    Guid userId,
    UpdateUserProfileRequest request,
    CancellationToken cancellationToken) =>
{
    var validationMessage = ProfileService.ValidateProfile(request);
    if (validationMessage is not null)
    {
        return Results.BadRequest(new { message = validationMessage });
    }

    try
    {
        var updated = await profileService.UpdateAsync(userId, request, cancellationToken);
        return Results.Ok(updated);
    }
    catch (ProfilePasswordMismatchException)
    {
        return Results.Json(
            new { message = "The current password is incorrect." },
            statusCode: StatusCodes.Status401Unauthorized);
    }
    catch (ProfileNotFoundException)
    {
        return Results.NotFound();
    }
    catch (DuplicateProfileEmailException)
    {
        return Results.Conflict(new { message = "That email address is already in use." });
    }
    catch (ProfilePhotoNotAllowedException)
    {
        return Results.Json(
            new { message = "Drivers cannot upload or modify profile photos." },
            statusCode: StatusCodes.Status403Forbidden);
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not update a user profile.");
        return Results.Json(
            new { message = "The database could not save your profile. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/users/{userId:guid}/password", async (
    Guid userId,
    ChangePasswordRequest request,
    CancellationToken cancellationToken) =>
{
    var validationMessage = ProfileService.ValidateNewPassword(request.NewPassword);
    if (string.IsNullOrEmpty(request.CurrentPassword) || validationMessage is not null)
    {
        return Results.BadRequest(new
        {
            message = string.IsNullOrEmpty(request.CurrentPassword)
                ? "Enter your current password."
                : validationMessage
        });
    }

    try
    {
        await profileService.ChangePasswordAsync(
            userId,
            request.CurrentPassword,
            request.NewPassword!,
            cancellationToken);
        return Results.NoContent();
    }
    catch (ProfilePasswordMismatchException)
    {
        return Results.Json(
            new { message = "The current password is incorrect." },
            statusCode: StatusCodes.Status401Unauthorized);
    }
    catch (ProfileNotFoundException)
    {
        return Results.NotFound();
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not change a user password.");
        return Results.Json(
            new { message = "The database could not change your password. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/users/{userId:guid}/notifications", async (
    Guid userId,
    CancellationToken cancellationToken) =>
{
    try
    {
        return Results.Ok(await extrasService.GetNotificationsAsync(userId, cancellationToken));
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load notifications.");
        return Results.Json(
            new { message = "The database is unavailable." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/users/{userId:guid}/notifications/{notificationId:long}/read", async (
    Guid userId,
    long notificationId,
    CancellationToken cancellationToken) =>
{
    await extrasService.MarkReadAsync(userId, notificationId, cancellationToken);
    return Results.NoContent();
});

app.MapPost("/api/users/{userId:guid}/notifications/read-all", async (
    Guid userId,
    CancellationToken cancellationToken) =>
{
    await extrasService.MarkAllReadAsync(userId, cancellationToken);
    return Results.NoContent();
});

app.MapGet("/api/drivers/{userId:guid}/workspace", async (
    Guid userId,
    CancellationToken cancellationToken) =>
{
    try
    {
        var workspace = await driverOperationsService.GetWorkspaceAsync(userId, cancellationToken);
        return workspace is null ? Results.NotFound() : Results.Ok(workspace);
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load a driver workspace.");
        return Results.Json(
            new { message = "The database is unavailable. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/drivers/{userId:guid}/trips", async (
    Guid userId,
    CreateDriverTripRequest request,
    CancellationToken cancellationToken) =>
{
    if (request.DepartureTime is null || request.ExpectedArrival is null)
    {
        return Results.BadRequest(new { message = "Enter both departure and arrival times." });
    }

    try
    {
        var tripId = await driverOperationsService.CreateTripAsync(
            userId,
            request.DepartureTime.Value,
            request.ExpectedArrival.Value,
            cancellationToken);
        return Results.Created(
            $"/api/drivers/{userId}/trips/{tripId}",
            new { trip_id = tripId, message = "Trip created." });
    }
    catch (InvalidTripTimeException)
    {
        return Results.BadRequest(new { message = "Departure must be in the future and arrival must be later." });
    }
    catch (DriverAssignmentUnavailableException)
    {
        return Results.Conflict(new { message = "No active bus assignment with a valid license is available." });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not create a driver trip.");
        return Results.Json(
            new { message = "The database could not save the trip. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapDelete("/api/drivers/{userId:guid}/trips/{tripId:long}", async (
    Guid userId,
    long tripId,
    CancellationToken cancellationToken) =>
{
    try
    {
        await driverOperationsService.ArchiveSoldOutTripAsync(userId, tripId, cancellationToken);
        return Results.NoContent();
    }
    catch (DriverTripNotFoundException)
    {
        return Results.NotFound();
    }
    catch (DriverTripNotSoldOutException)
    {
        return Results.Conflict(new { message = "A trip can only be removed after every seat is booked." });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not archive a driver trip.");
        return Results.Json(
            new { message = "The database could not update the trip. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/passengers/{passengerId:guid}/routes", async (
    Guid passengerId,
    CancellationToken cancellationToken) =>
{
    try
    {
        return Results.Ok(await passengerBookingService.GetRoutesAsync(passengerId, cancellationToken));
    }
    catch (PassengerAccountNotFoundException)
    {
        return Results.NotFound();
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load passenger routes.");
        return Results.Json(
            new { message = "The database is unavailable. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/passengers/{passengerId:guid}/trips", async (
    Guid passengerId,
    long? routeId,
    string? query,
    CancellationToken cancellationToken) =>
{
    try
    {
        return Results.Ok(await passengerBookingService.SearchTripsAsync(
            passengerId,
            routeId,
            query,
            cancellationToken));
    }
    catch (PassengerAccountNotFoundException)
    {
        return Results.NotFound();
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not search passenger trips.");
        return Results.Json(
            new { message = "The database is unavailable. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/passengers/{passengerId:guid}/trips/{tripId:long}/seats", async (
    Guid passengerId,
    long tripId,
    CancellationToken cancellationToken) =>
{
    try
    {
        return Results.Ok(await passengerBookingService.GetTripSeatsAsync(
            passengerId,
            tripId,
            cancellationToken));
    }
    catch (PassengerAccountNotFoundException)
    {
        return Results.NotFound();
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load trip seats.");
        return Results.Json(
            new { message = "The database is unavailable. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/passengers/{passengerId:guid}/holds/active", async (
    Guid passengerId,
    CancellationToken cancellationToken) =>
{
    try
    {
        var hold = await passengerBookingService.GetActiveSeatHoldAsync(passengerId, cancellationToken);
        return hold is null ? Results.NoContent() : Results.Ok(hold);
    }
    catch (PassengerAccountNotFoundException)
    {
        return Results.NotFound();
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load active seat hold.");
        return Results.Json(
            new { message = "The database is unavailable. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/passengers/{passengerId:guid}/trips/{tripId:long}/holds", async (
    Guid passengerId,
    long tripId,
    CreateSeatHoldRequest request,
    CancellationToken cancellationToken) =>
{
    try
    {
        var hold = await passengerBookingService.CreateSeatHoldAsync(
            passengerId,
            tripId,
            request,
            cancellationToken);
        return Results.Created(
            $"/api/passengers/{passengerId}/bookings/{hold.BookingId}",
            hold);
    }
    catch (InvalidSeatCountException)
    {
        return Results.BadRequest(new { message = "Choose between 1 and 8 seats." });
    }
    catch (PassengerExistingHoldException)
    {
        return Results.Conflict(new { message = "Finish or cancel your active 1-minute seat hold first." });
    }
    catch (PassengerAccountNotFoundException)
    {
        return Results.NotFound();
    }
    catch (PassengerTripUnavailableException)
    {
        return Results.Conflict(new { message = "This trip is no longer available for booking." });
    }
    catch (PassengerSeatsUnavailableException)
    {
        return Results.Conflict(new { message = "One or more selected seats are already held or booked." });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not reserve passenger seats.");
        return Results.Json(
            new { message = "The database could not reserve those seats. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapDelete("/api/passengers/{passengerId:guid}/bookings/{bookingId:long}", async (
    Guid passengerId,
    long bookingId,
    CancellationToken cancellationToken) =>
{
    try
    {
        await passengerBookingService.CancelBookingOrHoldAsync(passengerId, bookingId, cancellationToken);
        return Results.NoContent();
    }
    catch (PassengerAccountNotFoundException)
    {
        return Results.NotFound();
    }
    catch (PassengerBookingNotFoundException)
    {
        return Results.NotFound();
    }
    catch (PassengerBookingNotPayableException)
    {
        return Results.Conflict(new { message = "This booking cannot be cancelled after departure." });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not cancel booking.");
        return Results.Json(
            new { message = "The database could not cancel this booking." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/passengers/{passengerId:guid}/bookings/{bookingId:long}/pay", async (
    Guid passengerId,
    long bookingId,
    CompletePaymentRequest? request,
    CancellationToken cancellationToken) =>
{
    try
    {
        return Results.Ok(await passengerBookingService.CompleteSimulatedPaymentAsync(
            passengerId,
            bookingId,
            request?.PaymentMethod,
            cancellationToken));
    }
    catch (PassengerAccountNotFoundException)
    {
        return Results.NotFound();
    }
    catch (PassengerBookingNotFoundException)
    {
        return Results.NotFound();
    }
    catch (PassengerHoldExpiredException)
    {
        return Results.Conflict(new { message = "The 1-minute seat hold expired. Search again to book." });
    }
    catch (PassengerBookingNotPayableException)
    {
        return Results.Conflict(new { message = "This booking can no longer be paid." });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not complete simulated passenger payment.");
        return Results.Json(
            new { message = "The database could not complete payment. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapGet("/api/passengers/{passengerId:guid}/tickets", async (
    Guid passengerId,
    CancellationToken cancellationToken) =>
{
    try
    {
        return Results.Ok(await passengerBookingService.GetTicketHistoryAsync(
            passengerId,
            cancellationToken));
    }
    catch (PassengerAccountNotFoundException)
    {
        return Results.NotFound();
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not load passenger ticket history.");
        return Results.Json(
            new { message = "The database is unavailable. Please try again." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapDelete("/api/passengers/{passengerId:guid}/tickets/{ticketId:long}", async (
    Guid passengerId,
    long ticketId,
    CancellationToken cancellationToken) =>
{
    try
    {
        await passengerBookingService.CancelTicketAsync(passengerId, ticketId, cancellationToken);
        return Results.NoContent();
    }
    catch (PassengerAccountNotFoundException)
    {
        return Results.NotFound();
    }
    catch (PassengerBookingNotFoundException)
    {
        return Results.NotFound();
    }
    catch (PassengerBookingNotPayableException)
    {
        return Results.Conflict(new { message = "Only upcoming issued tickets can be cancelled." });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not cancel ticket.");
        return Results.Json(
            new { message = "The database could not cancel this ticket." },
            statusCode: StatusCodes.Status503ServiceUnavailable);
    }
});

app.MapPost("/api/passengers/{passengerId:guid}/trips/{tripId:long}/feedback", async (
    Guid passengerId,
    long tripId,
    SubmitFeedbackRequest request,
    CancellationToken cancellationToken) =>
{
    try
    {
        var saved = await extrasService.SubmitFeedbackAsync(
            passengerId,
            tripId,
            request.Rating,
            request.Comment,
            cancellationToken);
        return Results.Ok(saved);
    }
    catch (InvalidFeedbackException ex)
    {
        return Results.BadRequest(new { message = ex.Message });
    }
    catch (FeedbackNotAllowedException)
    {
        return Results.Conflict(new { message = "You can rate a trip only after purchasing a ticket for it." });
    }
    catch (SqlException exception)
    {
        app.Logger.LogError(exception, "Could not save trip feedback.");
        return Results.Json(
            new { message = "The database could not save your feedback." },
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

app.Logger.LogInformation("BusBooking API listening on http://127.0.0.1:5000.");
app.Run("http://127.0.0.1:5000");
