using BusTicket.Data.Entities;
using BusTicketBooking.API.DTOs;
using Microsoft.EntityFrameworkCore;
using ScriptUser = BusTicket.Data.Entities.ScriptSchema.User;

namespace BusTicketBooking.API.Services;

public sealed partial class UserService
{
    public async Task<ServiceResult<AdminUserDto>> UpdateUserAsync(string idOrCode, UpdateUserDto dto)
    {
        var existing = await FindUserAsync(idOrCode, includeRole: true);
        if (existing is null)
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status404NotFound, $"User '{idOrCode}' was not found.");
        }
        if (existing.Role.RoleName is not (UserRoles.TicketOfficer or UserRoles.Driver))
        {
            return FailureResult<AdminUserDto>(
                StatusCodes.Status403Forbidden,
                "Only Ticket Officer or Driver accounts can be edited through the desktop user-management screen.");
        }

        var validationError = ValidateRoleAndStatus(dto.Role, dto.Status, out var normalizedRole, out var normalizedStatus);
        if (validationError is not null)
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status400BadRequest, validationError);
        }
        if (!normalizedRole.Equals(existing.Role.RoleName, StringComparison.OrdinalIgnoreCase))
        {
            return FailureResult<AdminUserDto>(
                StatusCodes.Status400BadRequest,
                "An account cannot be changed to another role from the user editor.");
        }
        if (!string.IsNullOrEmpty(dto.NewPassword))
        {
            if (dto.NewPassword.Length < 6)
            {
                return FailureResult<AdminUserDto>(StatusCodes.Status400BadRequest, "New password must be at least 6 characters.");
            }
            if (dto.ConfirmNewPassword is not null && dto.NewPassword != dto.ConfirmNewPassword)
            {
                return FailureResult<AdminUserDto>(StatusCodes.Status400BadRequest, "New passwords do not match.");
            }
        }

        var email = dto.Email.Trim();
        if (await IsEmailTakenAsync(email, existing.UserId))
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status409Conflict, $"Email '{email}' is already registered.");
        }
        var username = dto.Username.Trim();
        if (string.IsNullOrWhiteSpace(username) || await IsUsernameTakenAsync(username, existing.UserId))
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status409Conflict, $"Username '{username}' is already in use.");
        }

        existing.FullName = dto.FullName.Trim();
        existing.Username = username;
        existing.Email = email;
        existing.PhoneNumber = dto.Phone.Trim();
        existing.AccountStatus = normalizedStatus;
        existing.RoleId = (await FindRoleAsync(normalizedRole)).RoleId;
        if (normalizedRole.Equals(UserRoles.Driver, StringComparison.OrdinalIgnoreCase))
        {
            var driver = await _context.Drivers.FirstAsync(item => item.UserId == existing.UserId);
            driver.DriverStatus = NormalizeDriverStatus(normalizedStatus);
        }
        if (!string.IsNullOrEmpty(dto.NewPassword))
        {
            existing.PasswordHash = _passwordHasher.HashPassword(existing, dto.NewPassword);
        }

        await _context.SaveChangesAsync();
        await _context.Entry(existing).Reference(user => user.Role).LoadAsync();
        return SuccessResult(ToDto(existing), StatusCodes.Status200OK, "User updated.");
    }

    public async Task<ServiceResult<AdminUserDto>> CreatePassengerAsync(CreatePassengerRequest dto)
    {
        var email = dto.Email.Trim();
        if (await IsEmailTakenAsync(email))
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status409Conflict, $"Email '{email}' is already registered.");
        }

        var role = await FindRoleAsync(UserRoles.Passenger);
        var passenger = new ScriptUser
        {
            RoleId = role.RoleId,
            FullName = dto.FullName.Trim(),
            Username = email,
            Email = email,
            PhoneNumber = dto.Phone.Trim(),
            AccountStatus = "Active",
            CreatedAt = DateTime.UtcNow,
            Role = role
        };
        passenger.PasswordHash = _passwordHasher.HashPassword(passenger, dto.Password);
        _context.Users.Add(passenger);
        await _context.SaveChangesAsync();
        return SuccessResult(ToDto(passenger), StatusCodes.Status201Created, "Passenger registered successfully.");
    }

    public async Task<ServiceResult<AdminUserDto>> UpdatePassengerAsync(
        string idOrCode,
        UpdatePassengerRequest dto)
    {
        var passenger = await FindUserAsync(idOrCode, includeRole: true);
        if (passenger is null)
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status404NotFound, "Passenger not found.");
        }
        if (!passenger.Role.RoleName.Equals(UserRoles.Passenger, StringComparison.OrdinalIgnoreCase))
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status403Forbidden, "Only passenger profiles can be updated here.");
        }

        var email = dto.Email.Trim();
        if (await IsEmailTakenAsync(email, passenger.UserId))
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status409Conflict, $"Email '{email}' is already registered.");
        }

        passenger.FullName = dto.FullName.Trim();
        passenger.Email = email;
        passenger.PhoneNumber = dto.Phone.Trim();
        passenger.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        return SuccessResult(ToDto(passenger), StatusCodes.Status200OK, "Passenger information updated.");
    }

    public async Task<ServiceResult<AdminUserDto>> GetPassengerAsync(string idOrCode)
    {
        var passenger = await FindUserAsync(idOrCode, asNoTracking: true, includeRole: true);
        if (passenger is null || !passenger.Role.RoleName.Equals(UserRoles.Passenger, StringComparison.OrdinalIgnoreCase))
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status404NotFound, "Passenger not found.");
        }

        return SuccessResult(ToDto(passenger), StatusCodes.Status200OK, "Passenger loaded.");
    }

    public async Task<ServiceResult<AdminUserDto>> ToggleStatusAsync(string idOrCode, string? currentAdminIdentifier)
    {
        var existing = await FindUserAsync(idOrCode, includeRole: true);
        if (existing is null)
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status404NotFound, $"User '{idOrCode}' was not found.");
        }
        if (IsSameUser(existing, currentAdminIdentifier))
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status400BadRequest, "You cannot deactivate your own account.");
        }

        existing.AccountStatus = existing.AccountStatus.Equals("Active", StringComparison.OrdinalIgnoreCase)
            ? "Inactive"
            : "Active";
        if (existing.Role.RoleName.Equals(UserRoles.Driver, StringComparison.OrdinalIgnoreCase))
        {
            var driver = await _context.Drivers.FirstAsync(item => item.UserId == existing.UserId);
            driver.DriverStatus = NormalizeDriverStatus(existing.AccountStatus);
        }
        await _context.SaveChangesAsync();
        return SuccessResult(ToDto(existing), StatusCodes.Status200OK, "Status updated.");
    }
}
