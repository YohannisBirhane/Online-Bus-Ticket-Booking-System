using BusTicket.Data.Entities;
using BusTicketBooking.API.DTOs;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ScriptUser = BusTicket.Data.Entities.ScriptSchema.User;

namespace BusTicketBooking.API.Services;

public sealed partial class UserService
{
    public async Task<ServiceResult<object?>> ChangePasswordAsync(string userIdentifier, ChangePasswordDto dto)
    {
        if (dto.ConfirmNewPassword is not null && dto.NewPassword != dto.ConfirmNewPassword)
        {
            return FailureResult<object?>(StatusCodes.Status400BadRequest, "New passwords do not match.");
        }

        var user = await FindUserAsync(userIdentifier);
        if (user is null)
        {
            return FailureResult<object?>(StatusCodes.Status404NotFound, "User account not found.");
        }

        if (_passwordHasher.VerifyHashedPassword(user, user.PasswordHash, dto.CurrentPassword) == PasswordVerificationResult.Failed)
        {
            return FailureResult<object?>(StatusCodes.Status400BadRequest, "Current password is incorrect.");
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, dto.NewPassword);
        await _context.SaveChangesAsync();
        return SuccessResult<object?>(null, StatusCodes.Status200OK, "Password changed successfully.");
    }

    public async Task<IReadOnlyList<AdminUserDto>> GetAllUsersAsync(
        string? role = null,
        string? status = null,
        string? search = null)
    {
        IQueryable<ScriptUser> query = _context.Users.AsNoTracking().Include(user => user.Role);
        if (!string.IsNullOrWhiteSpace(role))
        {
            var cleanRole = role.Trim().ToLowerInvariant();
            query = query.Where(user => user.Role.RoleName.ToLower() == cleanRole);
        }
        if (!string.IsNullOrWhiteSpace(status))
        {
            var cleanStatus = status.Trim().ToLowerInvariant();
            query = query.Where(user => user.AccountStatus.ToLower() == cleanStatus);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            if (Guid.TryParse(term, out var userId))
            {
                query = query.Where(user => user.UserId == userId);
            }
            else
            {
                query = query.Where(user =>
                    user.FullName.ToLower().Contains(term) ||
                        user.Username.ToLower().Contains(term) ||
                    user.Email.ToLower().Contains(term) ||
                    user.PhoneNumber.ToLower().Contains(term));
            }
        }

        return (await query.OrderBy(user => user.Email).ToListAsync()).Select(ToDto).ToList();
    }

    public async Task<UserSummaryDto> GetSummaryAsync()
    {
        var users = await _context.Users.AsNoTracking()
            .Select(user => new { user.AccountStatus, user.Role.RoleName })
            .ToListAsync();
        var active = users.Count(user => user.AccountStatus.Equals("Active", StringComparison.OrdinalIgnoreCase));
        var byRole = users.GroupBy(user => user.RoleName)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
        return new UserSummaryDto(users.Count, active, users.Count - active, byRole);
    }

    public Task<IReadOnlyList<AdminUserDto>> GetActiveDriversAsync() =>
        GetAllUsersAsync(role: UserRoles.Driver, status: "Active");

    public async Task<ServiceResult<AdminUserDto>> GetByIdAsync(string idOrCode)
    {
        var user = await FindUserAsync(idOrCode, asNoTracking: true, includeRole: true);
        return user is null
            ? new ServiceResult<AdminUserDto>(false, StatusCodes.Status404NotFound, $"User '{idOrCode}' was not found.")
            : new ServiceResult<AdminUserDto>(true, StatusCodes.Status200OK, "User loaded.", ToDto(user));
    }

    public async Task<ServiceResult<AdminUserDto>> CreateUserAsync(CreateUserDto dto)
    {
        var validationError = ValidateRoleAndStatus(dto.Role, dto.Status, out var normalizedRole, out var normalizedStatus);
        if (validationError is not null)
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status400BadRequest, validationError);
        }
        if (normalizedRole != UserRoles.TicketOfficer)
        {
            return FailureResult<AdminUserDto>(
                StatusCodes.Status400BadRequest,
                "Use Driver Management to create Driver accounts. This endpoint creates Ticket Officer accounts only.");
        }
        if (dto.ConfirmPassword is not null && dto.Password != dto.ConfirmPassword)
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status400BadRequest, "Passwords do not match.");
        }

        var email = dto.Email.Trim();
        if (await IsEmailTakenAsync(email))
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status409Conflict, $"Email '{email}' is already registered.");
        }
        var username = dto.Username.Trim();
        if (string.IsNullOrWhiteSpace(username) || await IsUsernameTakenAsync(username))
        {
            return FailureResult<AdminUserDto>(StatusCodes.Status409Conflict, $"Username '{username}' is already in use.");
        }

        var role = await FindRoleAsync(normalizedRole);
        var entity = new ScriptUser
        {
            RoleId = role.RoleId,
            FullName = dto.FullName.Trim(),
            Username = username,
            Email = email,
            PhoneNumber = dto.Phone.Trim(),
            AccountStatus = normalizedStatus,
            CreatedAt = DateTime.UtcNow
        };
        entity.PasswordHash = _passwordHasher.HashPassword(entity, dto.Password);
        _context.Users.Add(entity);
        await _context.SaveChangesAsync();
        entity.Role = role;
        return SuccessResult(ToDto(entity), StatusCodes.Status201Created, "User created successfully.");
    }
}
