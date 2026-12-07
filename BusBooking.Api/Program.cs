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

var app = builder.Build();
var signUpService = app.Services.GetRequiredService<PassengerSignUpService>();
await signUpService.EnsurePassengerRoleAsync(CancellationToken.None);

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

app.Logger.LogInformation("Signup API listening on http://127.0.0.1:5000.");
app.Run("http://127.0.0.1:5000");
