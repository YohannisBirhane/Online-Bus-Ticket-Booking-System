using BusTicket.Data.Context;
using BusTicket.Data.Entities;
using BusTicketBooking.API.DTOs;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace BusTicketBooking.API.Services;

public class UserService : IUserService
{
    private readonly AppDbContext _context;
    private readonly IPasswordHasher<User> _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;

    private static readonly Dictionary<string, string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Administrator"] = "Administrator",
        ["Passenger"] = "Passenger",
        ["Ticket Officer"] = "Ticket Officer",
        ["Driver"] = "Driver",
        ["Bus Manager"] = "Bus Manager"
    };

    private static readonly Dictionary<string, string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Active"] = "Active",
        ["Inactive"] = "Inactive"
    };

    public UserService(
        AppDbContext context,
        IPasswordHasher<User> passwordHasher,
        IJwtTokenService jwtTokenService)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
    }

    public async Task<AuthResponseDto> RegisterAsync(RegisterDto dto)
    {
        string rawEmail = dto.Email?.Trim() ?? string.Empty;
        string rawUsername = dto.Username?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(rawEmail) && string.IsNullOrWhiteSpace(rawUsername))
        {
            return new AuthResponseDto { Success = false, Message = "Username or Email is required." };
        }

        string username = !string.IsNullOrWhiteSpace(rawUsername)
            ? rawUsername
            : await GenerateUniqueUsernameAsync(rawEmail.Split('@')[0]);

        string email = !string.IsNullOrWhiteSpace(rawEmail)
            ? rawEmail
            : $"{username}@busbook.et";

        if (await _context.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower()))
        {
            return new AuthResponseDto { Success = false, Message = "Username already exists." };
        }

        if (await _context.Users.AnyAsync(u => u.Email.ToLower() == email.ToLower()))
        {
            return new AuthResponseDto { Success = false, Message = "Email address is already registered." };
        }

        var user = new User
        {
            UserCode = await GenerateNextUserCodeAsync(),
            FullName = string.IsNullOrWhiteSpace(dto.FullName) ? username : dto.FullName.Trim(),
            Username = username,
            Email = email,
            Phone = dto.Phone?.Trim() ?? string.Empty,
            Address = string.Empty,
            Role = "Passenger",
            Status = "Active",
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);

        _context.Users.Add(user);
        await _context.SaveChangesAsync();

        return BuildAuthSuccess(user, "User registered successfully.");
    }

    public async Task<AuthResponseDto> LoginAsync(LoginDto dto)
    {
        var identifier = dto.GetIdentifier().ToLower();
        if (string.IsNullOrWhiteSpace(identifier))
        {
            return new AuthResponseDto { Success = false, Message = "Username or Email is required." };
        }

        var user = await _context.Users.FirstOrDefaultAsync(u =>
            u.Username.ToLower() == identifier || u.Email.ToLower() == identifier);

        if (user is null)
        {
            return new AuthResponseDto { Success = false, Message = "Authentication failed." };
        }

        var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            return new AuthResponseDto { Success = false, Message = "Authentication failed." };
        }

        if (!user.Status.Equals("Active", StringComparison.OrdinalIgnoreCase))
        {
            return new AuthResponseDto { Success = false, Message = "Account is inactive. Contact an administrator." };
        }

        return BuildAuthSuccess(user, "Authenticated.");
    }

    public async Task<ServiceResult<UserAuthDto>> GetProfileAsync(string userIdentifier)
    {
        var user = await FindUserAsync(userIdentifier);
        if (user is null)
        {
            return new ServiceResult<UserAuthDto>(false, StatusCodes.Status404NotFound, "Authenticated user not found.");
        }

        return new ServiceResult<UserAuthDto>(
            true,
            StatusCodes.Status200OK,
            "Profile loaded.",
            new UserAuthDto(user.UserCode, user.FullName, user.Email, user.Phone, user.Role));
    }

    public async Task<ServiceResult<object?>> ChangePasswordAsync(string userIdentifier, ChangePasswordDto dto)
    {
        if (dto.ConfirmNewPassword is not null && dto.NewPassword != dto.ConfirmNewPassword)
        {
            return new ServiceResult<object?>(false, StatusCodes.Status400BadRequest, "New passwords do not match.");
        }

        var user = await FindUserAsync(userIdentifier);
        if (user is null)
        {
            return new ServiceResult<object?>(false, StatusCodes.Status404NotFound, "User account not found.");
        }

        var verifyResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, dto.CurrentPassword);
        if (verifyResult == PasswordVerificationResult.Failed)
        {
            return new ServiceResult<object?>(false, StatusCodes.Status400BadRequest, "Current password is incorrect.");
        }

        user.PasswordHash = _passwordHasher.HashPassword(user, dto.NewPassword);
        await _context.SaveChangesAsync();

        return new ServiceResult<object?>(true, StatusCodes.Status200OK, "Password changed successfully.");
    }

    public async Task<IReadOnlyList<AdminUserDto>> GetAllUsersAsync(
        string? role = null,
        string? status = null,
        string? search = null)
    {
        IQueryable<User> query = _context.Users.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(role))
        {
            var r = role.Trim().ToLower();
            query = query.Where(u => u.Role.ToLower() == r);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var st = status.Trim().ToLower();
            query = query.Where(u => u.Status.ToLower() == st);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(u =>
                u.UserCode.ToLower().Contains(term) ||
                u.FullName.ToLower().Contains(term) ||
                u.Username.ToLower().Contains(term) ||
                u.Email.ToLower().Contains(term) ||
                u.Phone.ToLower().Contains(term));
        }

        var users = await query.OrderBy(u => u.Id).ToListAsync();
        return users.Select(AdminUserDto.FromEntity).ToList();
    }

    public async Task<UserSummaryDto> GetSummaryAsync()
    {
        var users = await _context.Users.AsNoTracking().ToListAsync();
        int active = users.Count(u => u.Status.Equals("Active", StringComparison.OrdinalIgnoreCase));
        var byRole = users
            .GroupBy(u => u.Role)
            .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        return new UserSummaryDto(users.Count, active, users.Count - active, byRole);
    }

    public async Task<IReadOnlyList<AdminUserDto>> GetActiveDriversAsync() =>
        await GetAllUsersAsync(role: "Driver", status: "Active");

    public async Task<ServiceResult<AdminUserDto>> GetByIdAsync(string idOrCode)
    {
        var user = await FindUserAsync(idOrCode, asNoTracking: true);
        return user is null
            ? new ServiceResult<AdminUserDto>(false, StatusCodes.Status404NotFound, $"User '{idOrCode}' was not found.")
            : new ServiceResult<AdminUserDto>(true, StatusCodes.Status200OK, "User loaded.", AdminUserDto.FromEntity(user));
    }

    public async Task<ServiceResult<AdminUserDto>> CreateUserAsync(CreateUserDto dto)
    {
        var validationError = ValidateRoleAndStatus(dto.Role, dto.Status, out var normalizedRole, out var normalizedStatus);
        if (validationError is not null)
        {
            return new ServiceResult<AdminUserDto>(false, StatusCodes.Status400BadRequest, validationError);
        }

        if (dto.ConfirmPassword is not null && dto.Password != dto.ConfirmPassword)
        {
            return new ServiceResult<AdminUserDto>(false, StatusCodes.Status400BadRequest, "Passwords do not match.");
        }

        var conflict = await CheckUniquenessAsync(dto.Username, dto.Email);
        if (conflict is not null)
        {
            return new ServiceResult<AdminUserDto>(false, StatusCodes.Status409Conflict, conflict);
        }

        var entity = new User
        {
            UserCode = await GenerateNextUserCodeAsync(),
            FullName = dto.FullName.Trim(),
            Username = dto.Username.Trim(),
            Email = dto.Email.Trim(),
            Phone = dto.Phone.Trim(),
            Address = dto.Address.Trim(),
            Role = normalizedRole,
            Status = normalizedStatus,
            CreatedAt = DateTime.UtcNow
        };
        entity.PasswordHash = _passwordHasher.HashPassword(entity, dto.Password);

        _context.Users.Add(entity);
        await _context.SaveChangesAsync();

        return new ServiceResult<AdminUserDto>(
            true,
            StatusCodes.Status201Created,
            "User created successfully.",
            AdminUserDto.FromEntity(entity));
    }

    public async Task<ServiceResult<AdminUserDto>> UpdateUserAsync(string idOrCode, UpdateUserDto dto)
    {
        var existing = await FindUserAsync(idOrCode);
        if (existing is null)
        {
            return new ServiceResult<AdminUserDto>(false, StatusCodes.Status404NotFound, $"User '{idOrCode}' was not found.");
        }

        var validationError = ValidateRoleAndStatus(dto.Role, dto.Status, out var normalizedRole, out var normalizedStatus);
        if (validationError is not null)
        {
            return new ServiceResult<AdminUserDto>(false, StatusCodes.Status400BadRequest, validationError);
        }

        if (!string.IsNullOrEmpty(dto.NewPassword))
        {
            if (dto.NewPassword.Length < 6)
            {
                return new ServiceResult<AdminUserDto>(false, StatusCodes.Status400BadRequest, "New password must be at least 6 characters.");
            }
            if (dto.ConfirmNewPassword is not null && dto.NewPassword != dto.ConfirmNewPassword)
            {
                return new ServiceResult<AdminUserDto>(false, StatusCodes.Status400BadRequest, "New passwords do not match.");
            }
        }

        var conflict = await CheckUniquenessAsync(dto.Username, dto.Email, excludeId: existing.Id);
        if (conflict is not null)
        {
            return new ServiceResult<AdminUserDto>(false, StatusCodes.Status409Conflict, conflict);
        }

        existing.FullName = dto.FullName.Trim();
        existing.Username = dto.Username.Trim();
        existing.Email = dto.Email.Trim();
        existing.Phone = dto.Phone.Trim();
        existing.Address = dto.Address.Trim();
        existing.Role = normalizedRole;
        existing.Status = normalizedStatus;

        if (!string.IsNullOrEmpty(dto.NewPassword))
        {
            existing.PasswordHash = _passwordHasher.HashPassword(existing, dto.NewPassword);
        }

        await _context.SaveChangesAsync();
        return new ServiceResult<AdminUserDto>(true, StatusCodes.Status200OK, "User updated.", AdminUserDto.FromEntity(existing));
    }

    public async Task<ServiceResult<AdminUserDto>> ToggleStatusAsync(string idOrCode, string? currentAdminIdentifier)
    {
        var existing = await FindUserAsync(idOrCode);
        if (existing is null)
        {
            return new ServiceResult<AdminUserDto>(false, StatusCodes.Status404NotFound, $"User '{idOrCode}' was not found.");
        }

        if (IsSameUser(existing, currentAdminIdentifier))
        {
            return new ServiceResult<AdminUserDto>(false, StatusCodes.Status400BadRequest, "You cannot deactivate your own account.");
        }

        existing.Status = existing.Status.Equals("Active", StringComparison.OrdinalIgnoreCase)
            ? "Inactive"
            : "Active";

        await _context.SaveChangesAsync();
        return new ServiceResult<AdminUserDto>(true, StatusCodes.Status200OK, "Status updated.", AdminUserDto.FromEntity(existing));
    }

    public async Task<ServiceResult<object?>> ResetPasswordAsync(string idOrCode, ResetPasswordDto dto)
    {
        if (dto.ConfirmNewPassword is not null && dto.NewPassword != dto.ConfirmNewPassword)
        {
            return new ServiceResult<object?>(false, StatusCodes.Status400BadRequest, "New passwords do not match.");
        }

        var existing = await FindUserAsync(idOrCode);
        if (existing is null)
        {
            return new ServiceResult<object?>(false, StatusCodes.Status404NotFound, $"User '{idOrCode}' was not found.");
        }

        existing.PasswordHash = _passwordHasher.HashPassword(existing, dto.NewPassword);
        await _context.SaveChangesAsync();
        return new ServiceResult<object?>(true, StatusCodes.Status200OK, $"Password for '{existing.UserCode}' reset successfully.");
    }

    public async Task<ServiceResult<object?>> DeleteUserAsync(string idOrCode, string? currentAdminIdentifier)
    {
        var existing = await FindUserAsync(idOrCode);
        if (existing is null)
        {
            return new ServiceResult<object?>(false, StatusCodes.Status404NotFound, $"User '{idOrCode}' was not found.");
        }

        if (IsSameUser(existing, currentAdminIdentifier))
        {
            return new ServiceResult<object?>(false, StatusCodes.Status400BadRequest, "You cannot delete your own account.");
        }

        _context.Users.Remove(existing);
        await _context.SaveChangesAsync();
        return new ServiceResult<object?>(true, StatusCodes.Status204NoContent, "User deleted.");
    }

    private AuthResponseDto BuildAuthSuccess(User user, string message) => new()
    {
        Success = true,
        Message = message,
        Token = _jwtTokenService.GenerateToken(user),
        User = new UserAuthDto(user.UserCode, user.FullName, user.Email, user.Phone, user.Role)
    };

    private async Task<User?> FindUserAsync(string idOrCode, bool asNoTracking = false)
    {
        var query = asNoTracking ? _context.Users.AsNoTracking() : _context.Users;
        var clean = idOrCode.Trim();

        if (int.TryParse(clean, out int numericId))
        {
            return await query.FirstOrDefaultAsync(u => u.Id == numericId);
        }

        return await query.FirstOrDefaultAsync(u => u.UserCode.ToLower() == clean.ToLower());
    }

    private static bool IsSameUser(User target, string? currentIdentifier)
    {
        if (string.IsNullOrWhiteSpace(currentIdentifier)) return false;
        var clean = currentIdentifier.Trim();
        return target.UserCode.Equals(clean, StringComparison.OrdinalIgnoreCase) ||
               target.Id.ToString().Equals(clean, StringComparison.OrdinalIgnoreCase);
    }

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
            return "Invalid status. Allowed values: Active, Inactive.";
        }

        normalizedRole = validRole;
        normalizedStatus = validStatus;
        return null;
    }

    private async Task<string?> CheckUniquenessAsync(string username, string email, int? excludeId = null)
    {
        var cleanUsername = username.Trim().ToLower();
        bool usernameTaken = await _context.Users.AnyAsync(u =>
            u.Username.ToLower() == cleanUsername && (!excludeId.HasValue || u.Id != excludeId.Value));
        if (usernameTaken)
        {
            return $"Username '{username.Trim()}' is already in use.";
        }

        var cleanEmail = email.Trim().ToLower();
        bool emailTaken = await _context.Users.AnyAsync(u =>
            u.Email.ToLower() == cleanEmail && (!excludeId.HasValue || u.Id != excludeId.Value));
        if (emailTaken)
        {
            return $"Email '{email.Trim()}' is already registered.";
        }

        return null;
    }

    private async Task<string> GenerateNextUserCodeAsync()
    {
        var existingCodes = await _context.Users
            .AsNoTracking()
            .Select(u => u.UserCode)
            .ToListAsync();

        int maxNum = 0;
        foreach (var code in existingCodes)
        {
            if (code.StartsWith("USR", StringComparison.OrdinalIgnoreCase) &&
                int.TryParse(code.AsSpan(3), out int num) &&
                num > maxNum)
            {
                maxNum = num;
            }
        }
        return $"USR{(maxNum + 1):D3}";
    }

    private async Task<string> GenerateUniqueUsernameAsync(string baseName)
    {
        var clean = string.IsNullOrWhiteSpace(baseName) ? "passenger" : baseName.Trim();
        if (!await _context.Users.AnyAsync(u => u.Username.ToLower() == clean.ToLower()))
        {
            return clean;
        }

        int suffix = 1;
        while (await _context.Users.AnyAsync(u => u.Username.ToLower() == $"{clean}{suffix}".ToLower()))
        {
            suffix++;
        }
        return $"{clean}{suffix}";
    }
}
