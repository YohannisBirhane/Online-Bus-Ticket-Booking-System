namespace BusBooking.Api.Contracts;

public sealed record UserProfileResponse(
    Guid UserId,
    string RoleName,
    string FullName,
    string Email,
    string PhoneNumber,
    string? ProfileImage,
    DriverAssignmentSummary? DriverAssignment = null);

public sealed record UpdateUserProfileRequest(
    string? FullName,
    string? Email,
    string? PhoneNumber,
    string? ProfileImage,
    string? CurrentPassword);

public sealed record ChangePasswordRequest(
    string? CurrentPassword,
    string? NewPassword);
