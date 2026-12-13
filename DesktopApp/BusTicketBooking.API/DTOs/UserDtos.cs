using System.ComponentModel.DataAnnotations;
namespace BusTicketBooking.API.DTOs;

public record ServiceResult<T>(
    bool Success,
    int StatusCode,
    string Message,
    T? Data = default
);

public record AdminUserDto(
    string Id,
    string UserCode,
    string FullName,
    string Username,
    string Email,
    string Phone,
    string Address,
    string Role,
    string Status,
    DateTime CreatedAt
);

public class CreateUserDto
{
    [Required]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 3)]
    public string Username { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Phone { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = "Passenger";

    public string Status { get; set; } = "Active";

    [Required]
    [MinLength(6)]
    public string Password { get; set; } = string.Empty;

    public string? ConfirmPassword { get; set; }
}

public class UpdateUserDto
{
    [Required]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [StringLength(50, MinimumLength = 3)]
    public string Username { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Phone { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = string.Empty;

    [Required]
    public string Status { get; set; } = "Active";

    public string? NewPassword { get; set; }
    public string? ConfirmNewPassword { get; set; }
}

/// <summary>Fields required to register a passenger from the ticket counter.</summary>
public sealed record CreatePassengerRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public required string FullName { get; init; }

    [Required, EmailAddress, StringLength(254)]
    public required string Email { get; init; }

    [Required, StringLength(20, MinimumLength = 7)]
    public required string Phone { get; init; }

    [Required, MinLength(6)]
    public required string Password { get; init; }
}

/// <summary>Editable contact fields for an existing passenger profile.</summary>
public sealed record UpdatePassengerRequest
{
    [Required, StringLength(100, MinimumLength = 2)]
    public required string FullName { get; init; }

    [Required, EmailAddress, StringLength(254)]
    public required string Email { get; init; }

    [Required, StringLength(20, MinimumLength = 7)]
    public required string Phone { get; init; }
}

public class ResetPasswordDto
{
    [Required]
    [MinLength(6)]
    public string NewPassword { get; set; } = string.Empty;

    public string? ConfirmNewPassword { get; set; }
}

public record UserSummaryDto(
    int TotalUsers,
    int ActiveUsers,
    int InactiveUsers,
    Dictionary<string, int> ByRole
);

public sealed record ProfileDetailsDto(
    string Id,
    string FullName,
    string Username,
    string Email,
    string Phone,
    string Role,
    string Status,
    DateTime CreatedAt
);

public sealed class UpdateProfileDto
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [StringLength(20, MinimumLength = 7)]
    public string Phone { get; set; } = string.Empty;
}
