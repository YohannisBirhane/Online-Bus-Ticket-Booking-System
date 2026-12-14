using BusTicket.Data.Entities;
using BusTicket.Data.Context.ScriptSchema;
using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ScriptUser = BusTicket.Data.Entities.ScriptSchema.User;

namespace BusTicketBooking.API.Services;

public sealed partial class UserService : IUserService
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
}
