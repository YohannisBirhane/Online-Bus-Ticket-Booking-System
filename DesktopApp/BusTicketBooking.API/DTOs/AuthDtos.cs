using System.ComponentModel.DataAnnotations;

namespace BusTicketBooking.API.DTOs;

public class RegisterDto
{
    public string? Username { get; set; }
    public string? FullName { get; set; }

    [EmailAddress]
    public string? Email { get; set; }

    public string? Phone { get; set; }

    [Required]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters long.")]
    public string Password { get; set; } = string.Empty;
}

public class LoginDto
{
    // Supports either Email (Mobile/Desktop) or Username (Slide pattern)
    public string? Email { get; set; }
    public string? Username { get; set; }

    [Required]
    public string Password { get; set; } = string.Empty;

    public string GetIdentifier() =>
        !string.IsNullOrWhiteSpace(Email) ? Email.Trim() : (Username?.Trim() ?? string.Empty);
}

public class ChangePasswordDto
{
    [Required]
    public string CurrentPassword { get; set; } = string.Empty;

    [Required]
    [MinLength(6, ErrorMessage = "New password must be at least 6 characters long.")]
    public string NewPassword { get; set; } = string.Empty;

    public string? ConfirmNewPassword { get; set; }
}

public class AuthResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string? Token { get; set; }
    public UserAuthDto? User { get; set; }
}

public record UserAuthDto(
    string Id,
    string FullName,
    string Email,
    string? Phone,
    string Role
);
