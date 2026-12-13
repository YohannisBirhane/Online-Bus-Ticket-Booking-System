using System.ComponentModel.DataAnnotations;

namespace BusTicketBooking.API.DTOs;

/// <summary>Driver profile returned to authorized administrators.</summary>
public sealed record DriverResponse(
    Guid DriverId,
    Guid UserId,
    string FullName,
    string PhoneNumber,
    string Email,
    string? LicenseNumber,
    string? LicenseCategory,
    string Username,
    string AccountStatus,
    DateTimeOffset RegisteredAt);

/// <summary>Information required to create a Driver account and profile.</summary>
public sealed record CreateDriverRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public required string FullName { get; init; }

    [Required, Phone, StringLength(20)]
    [RegularExpression(@"^\+?[0-9][0-9\s().-]{5,19}$", ErrorMessage = "Enter a valid phone number.")]
    public required string PhoneNumber { get; init; }

    [Required, EmailAddress, StringLength(254)]
    public required string Email { get; init; }

    [Required, StringLength(50, MinimumLength = 2)]
    public required string LicenseNumber { get; init; }

    [Required, StringLength(30, MinimumLength = 1)]
    public required string LicenseCategory { get; init; }

    [Required, StringLength(50, MinimumLength = 3)]
    [RegularExpression(@"^[A-Za-z0-9._-]+$")]
    public required string Username { get; init; }

    [Required, MinLength(8)]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^\w\s]).{8,}$",
        ErrorMessage = "Password must include uppercase and lowercase letters, a number, and a symbol.")]
    public required string Password { get; init; }

    [Required]
    [RegularExpression("^(Active|Inactive)$", ErrorMessage = "Account status must be Active or Inactive.")]
    public string AccountStatus { get; init; } = "Active";
}

/// <summary>Editable personal and driving-license information for a Driver.</summary>
public sealed record UpdateDriverRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public required string FullName { get; init; }

    [Required, Phone, StringLength(20)]
    [RegularExpression(@"^\+?[0-9][0-9\s().-]{5,19}$", ErrorMessage = "Enter a valid phone number.")]
    public required string PhoneNumber { get; init; }

    [Required, EmailAddress, StringLength(254)]
    public required string Email { get; init; }

    [Required, StringLength(50, MinimumLength = 2)]
    public required string LicenseNumber { get; init; }

    [Required, StringLength(30, MinimumLength = 1)]
    public required string LicenseCategory { get; init; }
}

/// <summary>New account status for a Driver.</summary>
public sealed record UpdateDriverStatusRequest
{
    [Required]
    [RegularExpression("^(Active|Inactive)$", ErrorMessage = "Account status must be Active or Inactive.")]
    public required string AccountStatus { get; init; }
}

/// <summary>New password used when an administrator resets a Driver's credentials.</summary>
public sealed record ResetDriverPasswordRequest
{
    [Required, MinLength(8)]
    [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^\w\s]).{8,}$",
        ErrorMessage = "Password must include uppercase and lowercase letters, a number, and a symbol.")]
    public required string NewPassword { get; init; }

    [Required]
    public required string ConfirmNewPassword { get; init; }
}
