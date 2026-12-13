using BusTicket.Data.Context.ScriptSchema;
using BusTicket.Data.Entities;
using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ScriptUser = BusTicket.Data.Entities.ScriptSchema.User;

namespace BusTicketBooking.API.Services;

public sealed class DriverManagementService(
    ScriptDbContext context,
    IPasswordHasher<ScriptUser> passwordHasher) : IDriverManagementService
{
    public async Task<IReadOnlyList<DriverResponse>> GetAllAsync(
        string? status,
        string? search,
        CancellationToken cancellationToken)
    {
        IQueryable<Driver> query = context.Drivers
            .AsNoTracking()
            .Include(driver => driver.User);

        if (!string.IsNullOrWhiteSpace(status))
        {
            var cleanStatus = status.Trim().Equals("Active", StringComparison.OrdinalIgnoreCase)
                ? "Active"
                : "Inactive";
            query = query.Where(driver => driver.DriverStatus == cleanStatus);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(driver =>
                driver.User.FullName.ToLower().Contains(term) ||
                driver.User.PhoneNumber.ToLower().Contains(term) ||
                driver.User.Email.ToLower().Contains(term) ||
                driver.User.Username.ToLower().Contains(term) ||
                (driver.LicenseNumber != null && driver.LicenseNumber.ToLower().Contains(term)));
        }

        var drivers = await query
            .OrderBy(driver => driver.User.FullName)
            .ToListAsync(cancellationToken);
        return drivers.Select(ToResponse).ToList();
    }

    public async Task<DriverResponse?> GetByIdAsync(Guid driverId, CancellationToken cancellationToken)
    {
        var driver = await context.Drivers
            .AsNoTracking()
            .Include(item => item.User)
            .FirstOrDefaultAsync(item => item.DriverId == driverId, cancellationToken);
        return driver is null ? null : ToResponse(driver);
    }

    public async Task<ServiceResult<DriverResponse>> CreateAsync(
        CreateDriverRequest request,
        CancellationToken cancellationToken)
    {
        var email = request.Email.Trim();
        var username = request.Username.Trim();
        var licenseNumber = request.LicenseNumber.Trim();
        var status = NormalizeAccountStatus(request.AccountStatus);

        if (status is null)
        {
            return Failure<DriverResponse>(StatusCodes.Status400BadRequest, "Account status must be Active or Inactive.");
        }

        if (!IsStrongPassword(request.Password))
        {
            return Failure<DriverResponse>(
                StatusCodes.Status400BadRequest,
                "Password must be at least 8 characters and include uppercase and lowercase letters, a number, and a symbol.");
        }

        if (await IsEmailTakenAsync(email, cancellationToken))
        {
            return Failure<DriverResponse>(StatusCodes.Status409Conflict, "Email address is already registered.");
        }

        if (await IsUsernameTakenAsync(username, null, cancellationToken))
        {
            return Failure<DriverResponse>(StatusCodes.Status409Conflict, "Username is already in use.");
        }

        if (await IsLicenseTakenAsync(licenseNumber, null, cancellationToken))
        {
            return Failure<DriverResponse>(StatusCodes.Status409Conflict, "Driving license number is already registered.");
        }

        var role = await context.Roles
            .FirstOrDefaultAsync(item => item.RoleName == UserRoles.Driver, cancellationToken);
        if (role is null)
        {
            throw new InvalidOperationException("The Driver role has not been initialized.");
        }

        var user = new ScriptUser
        {
            RoleId = role.RoleId,
            FullName = request.FullName.Trim(),
            Username = username,
            Email = email,
            PhoneNumber = request.PhoneNumber.Trim(),
            AccountStatus = status,
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, request.Password);

        var driver = new Driver
        {
            User = user,
            DriverStatus = status,
            LicenseNumber = licenseNumber,
            LicenseCategory = request.LicenseCategory.Trim(),
            AssignedAt = DateTime.UtcNow
        };

        context.Drivers.Add(driver);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            return Failure<DriverResponse>(
                StatusCodes.Status409Conflict,
                "Email, username, or driving license number is already registered.");
        }

        return new ServiceResult<DriverResponse>(
            true,
            StatusCodes.Status201Created,
            "Driver registered successfully.",
            ToResponse(driver));
    }

    public async Task<ServiceResult<DriverResponse>> UpdateAsync(
        Guid driverId,
        UpdateDriverRequest request,
        CancellationToken cancellationToken)
    {
        var driver = await context.Drivers
            .Include(item => item.User)
            .FirstOrDefaultAsync(item => item.DriverId == driverId, cancellationToken);
        if (driver is null)
        {
            return Failure<DriverResponse>(StatusCodes.Status404NotFound, "Driver was not found.");
        }

        var email = request.Email.Trim();
        var licenseNumber = request.LicenseNumber.Trim();
        if (await IsEmailTakenAsync(email, cancellationToken, driver.UserId))
        {
            return Failure<DriverResponse>(StatusCodes.Status409Conflict, "Email address is already registered.");
        }

        if (await IsLicenseTakenAsync(licenseNumber, driver.DriverId, cancellationToken))
        {
            return Failure<DriverResponse>(StatusCodes.Status409Conflict, "Driving license number is already registered.");
        }

        driver.User.FullName = request.FullName.Trim();
        driver.User.PhoneNumber = request.PhoneNumber.Trim();
        driver.User.Email = email;
        driver.User.UpdatedAt = DateTime.UtcNow;
        driver.LicenseNumber = licenseNumber;
        driver.LicenseCategory = request.LicenseCategory.Trim();

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsUniqueConstraintViolation(exception))
        {
            return Failure<DriverResponse>(
                StatusCodes.Status409Conflict,
                "Email or driving license number is already registered.");
        }

        return new ServiceResult<DriverResponse>(
            true,
            StatusCodes.Status200OK,
            "Driver information updated.",
            ToResponse(driver));
    }

    public async Task<ServiceResult<DriverResponse>> UpdateStatusAsync(
        Guid driverId,
        UpdateDriverStatusRequest request,
        CancellationToken cancellationToken)
    {
        var status = NormalizeAccountStatus(request.AccountStatus);
        if (status is null)
        {
            return Failure<DriverResponse>(StatusCodes.Status400BadRequest, "Account status must be Active or Inactive.");
        }

        var driver = await context.Drivers
            .Include(item => item.User)
            .FirstOrDefaultAsync(item => item.DriverId == driverId, cancellationToken);
        if (driver is null)
        {
            return Failure<DriverResponse>(StatusCodes.Status404NotFound, "Driver was not found.");
        }

        driver.DriverStatus = status;
        driver.User.AccountStatus = status;
        driver.User.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);

        return new ServiceResult<DriverResponse>(
            true,
            StatusCodes.Status200OK,
            "Driver account status updated.",
            ToResponse(driver));
    }

    public async Task<ServiceResult<object?>> ResetPasswordAsync(
        Guid driverId,
        ResetDriverPasswordRequest request,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(request.NewPassword, request.ConfirmNewPassword, StringComparison.Ordinal))
        {
            return Failure<object?>(StatusCodes.Status400BadRequest, "Passwords do not match.");
        }

        if (!IsStrongPassword(request.NewPassword))
        {
            return Failure<object?>(
                StatusCodes.Status400BadRequest,
                "Password must be at least 8 characters and include uppercase and lowercase letters, a number, and a symbol.");
        }

        var driver = await context.Drivers
            .Include(item => item.User)
            .FirstOrDefaultAsync(item => item.DriverId == driverId, cancellationToken);
        if (driver is null)
        {
            return Failure<object?>(StatusCodes.Status404NotFound, "Driver was not found.");
        }

        driver.User.PasswordHash = passwordHasher.HashPassword(driver.User, request.NewPassword);
        driver.User.UpdatedAt = DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);
        return new ServiceResult<object?>(true, StatusCodes.Status204NoContent, "Driver password reset successfully.");
    }

    private Task<bool> IsEmailTakenAsync(
        string email,
        CancellationToken cancellationToken,
        Guid? excludingUserId = null)
    {
        var cleanEmail = email.Trim().ToLowerInvariant();
        return context.Users.AnyAsync(user =>
            (user.Email.ToLower() == cleanEmail || user.Username.ToLower() == cleanEmail) &&
            (!excludingUserId.HasValue || user.UserId != excludingUserId.Value), cancellationToken);
    }

    private Task<bool> IsUsernameTakenAsync(
        string username,
        Guid? excludingUserId,
        CancellationToken cancellationToken)
    {
        var cleanUsername = username.Trim().ToLowerInvariant();
        return context.Users.AnyAsync(user =>
            (user.Username.ToLower() == cleanUsername || user.Email.ToLower() == cleanUsername) &&
            (!excludingUserId.HasValue || user.UserId != excludingUserId.Value), cancellationToken);
    }

    private Task<bool> IsLicenseTakenAsync(
        string licenseNumber,
        Guid? excludingDriverId,
        CancellationToken cancellationToken)
    {
        var cleanLicenseNumber = licenseNumber.Trim().ToLowerInvariant();
        return context.Drivers.AnyAsync(driver =>
            driver.LicenseNumber != null &&
            driver.LicenseNumber.ToLower() == cleanLicenseNumber &&
            (!excludingDriverId.HasValue || driver.DriverId != excludingDriverId.Value), cancellationToken);
    }

    private static DriverResponse ToResponse(Driver driver) => new(
        driver.DriverId,
        driver.UserId,
        driver.User.FullName,
        driver.User.PhoneNumber,
        driver.User.Email,
        driver.LicenseNumber,
        driver.LicenseCategory,
        driver.User.Username,
        driver.User.AccountStatus,
        new DateTimeOffset(DateTime.SpecifyKind(driver.User.CreatedAt, DateTimeKind.Utc)));

    private static string? NormalizeAccountStatus(string status) =>
        status.Trim().Equals("Active", StringComparison.OrdinalIgnoreCase) ? "Active" :
        status.Trim().Equals("Inactive", StringComparison.OrdinalIgnoreCase) ? "Inactive" :
        null;

    private static bool IsStrongPassword(string password) =>
        password.Length >= 8 &&
        password.Any(char.IsUpper) &&
        password.Any(char.IsLower) &&
        password.Any(char.IsDigit) &&
        password.Any(character => !char.IsLetterOrDigit(character) && !char.IsWhiteSpace(character));

    private static bool IsUniqueConstraintViolation(DbUpdateException exception) =>
        exception.GetBaseException() is SqlException { Number: 2601 or 2627 };

    private static ServiceResult<T> Failure<T>(int statusCode, string message) =>
        new(false, statusCode, message);
}
