using BusTicket.Data.Entities;
using BusTicket.Data.Context.ScriptSchema;
using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ScriptUser = BusTicket.Data.Entities.ScriptSchema.User;

namespace BusTicketBooking.API.Services;

public sealed class UserService : IUserService
{
    private readonly ScriptDbContext _context;
    private readonly IPasswordHasher<ScriptUser> _passwordHasher;
    private readonly IJwtTokenService _jwtTokenService;

    private static readonly Dictionary<string, string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        [UserRoles.Administrator] = UserRoles.Administrator,
        [UserRoles.Passenger] = UserRoles.Passenger,
        [UserRoles.TicketOfficer] = UserRoles.TicketOfficer,
        [UserRoles.Driver] = UserRoles.Driver,
        [UserRoles.BusManager] = UserRoles.BusManager
    };

    private static readonly Dictionary<string, string> AllowedStatuses = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Active"] = "Active",
        ["Inactive"] = "Inactive",
        ["Suspended"] = "Suspended",
        ["Pending"] = "Pending"
    };

    public UserService(
        ScriptDbContext context,
        IPasswordHasher<ScriptUser> passwordHasher,
        IJwtTokenService jwtTokenService)
    {
        _context = context;
        _passwordHasher = passwordHasher;
        _jwtTokenService = jwtTokenService;
    }

    public async Task<AuthResponseDto> RegisterAsync(RegisterDto dto)
    {
        var email = dto.Email?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(email))
        {
            return Failure("Email is required.");
        }

        if (await _context.Users.AnyAsync(user => user.Email.ToLower() == email.ToLower()))
        {
            return Failure("Email address is already registered.");
        }

        var username = string.IsNullOrWhiteSpace(dto.Username) ? email : dto.Username.Trim();
        if (await IsUsernameTakenAsync(username))
        {
            return Failure("Username is already in use.");
        }

        var role = await FindRoleAsync(UserRoles.Passenger);
        var user = new ScriptUser
        {
            RoleId = role.RoleId,
            FullName = string.IsNullOrWhiteSpace(dto.FullName) ? email : dto.FullName.Trim(),
            Username = username,
            Email = email,
            PhoneNumber = dto.Phone?.Trim() ?? string.Empty,
            AccountStatus = "Active",
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = _passwordHasher.HashPassword(user, dto.Password);

        _context.Users.Add(user);
        await _context.SaveChangesAsync();
        user.Role = role;
        return BuildAuthSuccess(user, "User registered successfully.");
    }

    public async Task<AuthResponseDto> LoginAsync(LoginDto dto)
    {
        var email = dto.GetIdentifier().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(email))
        {
            return Failure("Email is required.");
        }

        var user = await _context.Users
            .Include(item => item.Role)
            .FirstOrDefaultAsync(item =>
                item.Email.ToLower() == email || item.Username.ToLower() == email);
        if (user is null ||
            _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, dto.Password) == PasswordVerificationResult.Failed)
        {
            return Failure("Authentication failed.");
        }

        if (!user.AccountStatus.Equals("Active", StringComparison.OrdinalIgnoreCase))
        {
            return Failure("Account is inactive. Contact an administrator.");
        }

        return BuildAuthSuccess(user, "Authenticated.");
    }

    public async Task<ServiceResult<UserAuthDto>> GetProfileAsync(string userIdentifier)
    {
        var user = await FindUserAsync(userIdentifier, includeRole: true);
        return user is null
            ? new ServiceResult<UserAuthDto>(false, StatusCodes.Status404NotFound, "Authenticated user not found.")
            : new ServiceResult<UserAuthDto>(
                true,
                StatusCodes.Status200OK,
                "Profile loaded.",
                new UserAuthDto(user.UserId.ToString(), user.FullName, user.Email, user.PhoneNumber, user.Role.RoleName));
    }

    public async Task<ServiceResult<ProfileDetailsDto>> GetProfileDetailsAsync(string userIdentifier)
    {
        var user = await FindUserAsync(userIdentifier, asNoTracking: true, includeRole: true);
        return user is null
            ? FailureResult<ProfileDetailsDto>(StatusCodes.Status404NotFound, "Authenticated user not found.")
            : SuccessResult(ToProfileDetailsDto(user), StatusCodes.Status200OK, "Profile loaded.");
    }

    public async Task<ServiceResult<ProfileDetailsDto>> UpdateProfileAsync(string userIdentifier, UpdateProfileDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.FullName) || dto.FullName.Trim().Length < 2)
        {
            return FailureResult<ProfileDetailsDto>(StatusCodes.Status400BadRequest, "Full name must be at least 2 characters.");
        }
        if (string.IsNullOrWhiteSpace(dto.Phone) || dto.Phone.Trim().Length < 7)
        {
            return FailureResult<ProfileDetailsDto>(StatusCodes.Status400BadRequest, "Enter a valid phone number (at least 7 characters).");
        }

        var user = await FindUserAsync(userIdentifier, includeRole: true);
        if (user is null)
        {
            return FailureResult<ProfileDetailsDto>(StatusCodes.Status404NotFound, "Authenticated user not found.");
        }

        user.FullName = dto.FullName.Trim();
        user.PhoneNumber = dto.Phone.Trim();
        user.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync();

        return SuccessResult(ToProfileDetailsDto(user), StatusCodes.Status200OK, "Profile updated successfully.");
    }

    private static ProfileDetailsDto ToProfileDetailsDto(ScriptUser user) => new(
        user.UserId.ToString(),
        user.FullName,
        user.Username,
        user.Email,
        user.PhoneNumber,
        user.Role.RoleName,
        user.AccountStatus,
        DateTime.SpecifyKind(user.CreatedAt, DateTimeKind.Utc));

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

    private AuthResponseDto BuildAuthSuccess(ScriptUser user, string message) => new()
    {
        Success = true,
        Message = message,
        Token = _jwtTokenService.GenerateToken(user),
        User = new UserAuthDto(user.UserId.ToString(), user.FullName, user.Email, user.PhoneNumber, user.Role.RoleName)
    };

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
