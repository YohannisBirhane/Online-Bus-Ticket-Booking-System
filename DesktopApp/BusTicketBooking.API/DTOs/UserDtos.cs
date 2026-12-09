using System.ComponentModel.DataAnnotations;
using BusTicket.Data.Entities;

namespace BusTicketBooking.API.DTOs;

public record ServiceResult<T>(
    bool Success,
    int StatusCode,
    string Message,
    T? Data = default
);

public record AdminUserDto(
    int Id,
    string UserCode,
    string FullName,
    string Username,
    string Email,
    string Phone,
    string Address,
    string Role,
    string Status,
    DateTime CreatedAt
)
{
    public static AdminUserDto FromEntity(User entity) => new(
        entity.Id,
        entity.UserCode,
        entity.FullName,
        entity.Username,
        entity.Email,
        entity.Phone,
        entity.Address,
        entity.Role,
        entity.Status,
        entity.CreatedAt);
}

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
