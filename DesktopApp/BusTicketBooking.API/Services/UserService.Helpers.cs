using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.EntityFrameworkCore;
using ScriptUser = BusTicket.Data.Entities.ScriptSchema.User;

namespace BusTicketBooking.API.Services;

public sealed partial class UserService
{
    public async Task<ServiceResult<object?>> ResetPasswordAsync(string idOrCode, ResetPasswordDto dto)
    {
        if (dto.ConfirmNewPassword is not null && dto.NewPassword != dto.ConfirmNewPassword)
        {
            return FailureResult<object?>(StatusCodes.Status400BadRequest, "New passwords do not match.");
        }
        var existing = await FindUserAsync(idOrCode);
        if (existing is null)
        {
            return FailureResult<object?>(StatusCodes.Status404NotFound, $"User '{idOrCode}' was not found.");
        }

        existing.PasswordHash = _passwordHasher.HashPassword(existing, dto.NewPassword);
        await _context.SaveChangesAsync();
        return SuccessResult<object?>(null, StatusCodes.Status200OK, "Password reset successfully.");
    }

    public async Task<ServiceResult<object?>> DeleteUserAsync(string idOrCode, string? currentAdminIdentifier)
    {
        var existing = await FindUserAsync(idOrCode);
        if (existing is null)
        {
            return FailureResult<object?>(StatusCodes.Status404NotFound, $"User '{idOrCode}' was not found.");
        }
        if (IsSameUser(existing, currentAdminIdentifier))
        {
            return FailureResult<object?>(StatusCodes.Status400BadRequest, "You cannot delete your own account.");
        }

        var driver = await _context.Drivers.FirstOrDefaultAsync(item => item.UserId == existing.UserId);
        if (driver is not null)
        {
            if (await _context.Trips.AnyAsync(trip => trip.DriverId == driver.DriverId) ||
                await _context.Buses.AnyAsync(bus => bus.DriverId == driver.DriverId) ||
                await _context.DriverAssignments.AnyAsync(assignment => assignment.DriverId == driver.DriverId))
            {
                return FailureResult<object?>(StatusCodes.Status409Conflict, "A driver assigned to a bus or trip cannot be deleted.");
            }
            _context.Drivers.Remove(driver);
        }

        _context.Users.Remove(existing);
        await _context.SaveChangesAsync();
        return SuccessResult<object?>(null, StatusCodes.Status204NoContent, "User deleted.");
    }

    private AuthResponseDto BuildAuthSuccess(ScriptUser user, string message)
    {
        var token = _jwtTokenService.GenerateToken(user);
        return new AuthResponseDto
        {
            Success = true,
            Message = message,
            Token = token,
            User = new UserAuthDto(user.UserId.ToString(), user.FullName, user.Email, user.PhoneNumber, user.Role.RoleName),
            AccessToken = token,
            ExpiresAt = DateTimeOffset.UtcNow.AddHours(2),
            UserId = user.UserId.ToString(),
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            Role = user.Role.RoleName
        };
    }

    private async Task<ScriptUser?> FindUserAsync(
        string idOrCode,
        bool asNoTracking = false,
        bool includeRole = false)
    {
        if (!Guid.TryParse(idOrCode.Trim(), out var userId))
        {
            return null;
        }

        IQueryable<ScriptUser> query = asNoTracking ? _context.Users.AsNoTracking() : _context.Users;
        if (includeRole)
        {
            query = query.Include(user => user.Role);
        }
        return await query.FirstOrDefaultAsync(user => user.UserId == userId);
    }

    private async Task<Role> FindRoleAsync(string roleName) =>
        await _context.Roles.FirstOrDefaultAsync(role => role.RoleName == roleName)
        ?? throw new InvalidOperationException($"Required role '{roleName}' has not been seeded.");

    private Task<bool> IsEmailTakenAsync(string email, Guid? excludingUserId = null)
    {
        var cleanEmail = email.Trim().ToLowerInvariant();
        return _context.Users.AnyAsync(user =>
            (user.Email.ToLower() == cleanEmail || user.Username.ToLower() == cleanEmail) &&
            (!excludingUserId.HasValue || user.UserId != excludingUserId.Value));
    }

    private Task<bool> IsUsernameTakenAsync(string username, Guid? excludingUserId = null)
    {
        var cleanUsername = username.Trim().ToLowerInvariant();
        return _context.Users.AnyAsync(user =>
            (user.Username.ToLower() == cleanUsername || user.Email.ToLower() == cleanUsername) &&
            (!excludingUserId.HasValue || user.UserId != excludingUserId.Value));
    }

    private static AdminUserDto ToDto(ScriptUser user) => new(
        user.UserId.ToString(),
        user.UserId.ToString(),
        user.FullName,
        user.Username,
        user.Email,
        user.PhoneNumber,
        string.Empty,
        user.Role.RoleName,
        user.AccountStatus,
        user.CreatedAt);

    private static bool IsSameUser(ScriptUser target, string? currentIdentifier) =>
        Guid.TryParse(currentIdentifier, out var currentUserId) && target.UserId == currentUserId;

    private static string NormalizeDriverStatus(string accountStatus) => accountStatus switch
    {
        "Active" => "Active",
        "Suspended" => "Suspended",
        _ => "Inactive"
    };

    private static string? ValidateRoleAndStatus(
        string role,
        string status,
        out string normalizedRole,
        out string normalizedStatus)
    {
        normalizedRole = string.Empty;
        normalizedStatus = string.Empty;
        if (!AllowedRoles.TryGetValue(role.Trim(), out var validRole))
        {
            return $"Invalid role '{role}'. Allowed roles: {string.Join(", ", AllowedRoles.Values)}.";
        }
        if (!AllowedStatuses.TryGetValue(status.Trim(), out var validStatus))
        {
            return "Invalid status. Allowed values: Active, Inactive, Suspended, Pending.";
        }
        normalizedRole = validRole;
        normalizedStatus = validStatus;
        return null;
    }

    private static AuthResponseDto Failure(string message) => new() { Success = false, Message = message };

    private static ServiceResult<T> SuccessResult<T>(T? value, int statusCode, string message) =>
        new(true, statusCode, message, value);

    private static ServiceResult<T> FailureResult<T>(int statusCode, string message) =>
        new(false, statusCode, message);
}
