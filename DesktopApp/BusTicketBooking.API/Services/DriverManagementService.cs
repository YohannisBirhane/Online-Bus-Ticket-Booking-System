using BusTicket.Data.Context.ScriptSchema;
using BusTicket.Data.Entities;
using BusTicket.Data.Entities.ScriptSchema;
using BusTicketBooking.API.DTOs;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ScriptUser = BusTicket.Data.Entities.ScriptSchema.User;

namespace BusTicketBooking.API.Services;

public sealed partial class DriverManagementService(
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
}
