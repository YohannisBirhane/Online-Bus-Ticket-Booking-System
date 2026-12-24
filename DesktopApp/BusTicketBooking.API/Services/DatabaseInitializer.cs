using BusTicket.Data.Context.ScriptSchema;
using BusTicket.Data.Entities;
using BusTicket.Data.Entities.ScriptSchema;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ScriptUser = BusTicket.Data.Entities.ScriptSchema.User;

namespace BusTicketBooking.API.Services;

public sealed class DatabaseInitializer(
    ScriptDbContext context,
    IConfiguration configuration,
    IPasswordHasher<ScriptUser> passwordHasher,
    ILogger<DatabaseInitializer> logger)
{
    private static readonly (string Name, string Description)[] Roles =
    [
        (UserRoles.Administrator, "System administrator"),
        (UserRoles.Passenger, "Bus passenger"),
        (UserRoles.TicketOfficer, "Ticketing and boarding officer"),
        (UserRoles.Driver, "Bus driver"),
        (UserRoles.BusManager, "Bus fleet manager"),
        (UserRoles.LineupManager, "Driver Lineup Manager for station arrivals and route queue")
    ];

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await context.Database.MigrateAsync(cancellationToken);

        foreach (var (name, description) in Roles)
        {
            var existingRole = await context.Roles.FirstOrDefaultAsync(role => role.RoleName == name, cancellationToken);
            if (existingRole is null)
            {
                context.Roles.Add(new Role
                {
                    RoleName = name,
                    Description = description,
                    Permissions = SystemSettingsService.GetDefaultPermissions(name)
                });
            }
            else if (string.IsNullOrWhiteSpace(existingRole.Permissions))
            {
                existingRole.Permissions = SystemSettingsService.GetDefaultPermissions(name);
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        if (!await context.SystemSettings.AnyAsync(item => item.SettingId == SystemSettingsService.PrimarySettingId, cancellationToken))
        {
            context.SystemSettings.Add(SystemSettingsService.CreateDefaultSetting());
            await context.SaveChangesAsync(cancellationToken);
        }

        foreach (var levelName in new[] { "Standard", "Economy", "Business", "Premium", "Luxury", "Semi-Luxury", "Mini-Bus" })
        {
            if (!await context.BusLevels.AnyAsync(level => level.LevelName == levelName, cancellationToken))
            {
                context.BusLevels.Add(new BusLevel
                {
                    LevelName = levelName,
                    Description = $"{levelName} passenger service level"
                });
            }
        }

        await context.SaveChangesAsync(cancellationToken);

        var administratorRole = await context.Roles
            .FirstAsync(role => role.RoleName == UserRoles.Administrator, cancellationToken);
        if (await context.Users.AnyAsync(user => user.RoleId == administratorRole.RoleId, cancellationToken))
        {
            return;
        }

        var password = configuration["BootstrapAdmin:Password"];
        if (string.IsNullOrWhiteSpace(password) || password.Length < 12)
        {
            throw new InvalidOperationException(
                "No administrator account exists. Configure BootstrapAdmin:Password with a value at least 12 characters long using .NET user-secrets, then restart the API.");
        }

        var email = configuration["BootstrapAdmin:Email"]?.Trim();
        if (string.IsNullOrWhiteSpace(email))
        {
            email = "admin@busbook.et";
        }
        if (await context.Users.AnyAsync(
                user => user.Email.ToLower() == email.ToLower(),
                cancellationToken))
        {
            throw new InvalidOperationException(
                "The configured initial administrator email is already used by another account.");
        }

        var administrator = new ScriptUser
        {
            RoleId = administratorRole.RoleId,
            FullName = configuration["BootstrapAdmin:FullName"]?.Trim() is { Length: > 0 } fullName
                ? fullName
                : "System Administrator",
            Username = email,
            Email = email,
            PhoneNumber = string.Empty,
            AccountStatus = "Active",
            CreatedAt = DateTime.UtcNow
        };
        administrator.PasswordHash = passwordHasher.HashPassword(administrator, password);
        context.Users.Add(administrator);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("The initial administrator account {Email} was created.", email);
    }
}
