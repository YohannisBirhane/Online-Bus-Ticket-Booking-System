namespace BusBooking.Api.Contracts;

public sealed record LoginRequest(string? Email, string? Password, string? RoleName);

public sealed record LoginResponse(
    bool Success,
    string Message,
    Guid? UserId,
    string? FullName,
    string? RoleName);
