using BusTicket.Data.Context.ScriptSchema;
using BusTicket.Data.Entities;
using BusTicket.Data.Entities.ScriptSchema;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RouteEntity = BusTicket.Data.Entities.ScriptSchema.Route;
using ScriptUser = BusTicket.Data.Entities.ScriptSchema.User;

namespace BusTicketBooking.API.Services;

public sealed partial class DemoDataSeeder(
    ScriptDbContext context,
    IPasswordHasher<ScriptUser> passwordHasher,
    ILogger<DemoDataSeeder> logger)
{
    public const string DemoPassword = "Pass@1234";

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var roles = await context.Roles.ToDictionaryAsync(r => r.RoleName, StringComparer.OrdinalIgnoreCase, cancellationToken);
        var busLevels = await context.BusLevels.ToDictionaryAsync(l => l.LevelName, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var admin = await EnsureUserAsync(roles[UserRoles.Administrator].RoleId, "System Administrator", "admin@busbook.et", "+251911000001", cancellationToken);
        var officer1 = await EnsureUserAsync(roles[UserRoles.TicketOfficer].RoleId, "Dawit Tadesse", "officer1@busbook.et", "+251911100001", cancellationToken);
        var officer2 = await EnsureUserAsync(roles[UserRoles.TicketOfficer].RoleId, "Selamawit Bekele", "officer2@busbook.et", "+251911100002", cancellationToken);

        _ = await EnsureUserAsync(roles[UserRoles.LineupManager].RoleId, "Biruk Tesfaye", "lineup1@busbook.et", "+251911200001", cancellationToken);
        _ = await EnsureUserAsync(roles[UserRoles.LineupManager].RoleId, "Rahel Girma", "lineup2@busbook.et", "+251911200002", cancellationToken);

        var passengers = new List<ScriptUser>
        {
            await EnsureUserAsync(roles[UserRoles.Passenger].RoleId, "Abebe Kebede", "passenger1@busbook.et", "+251911300001", cancellationToken),
            await EnsureUserAsync(roles[UserRoles.Passenger].RoleId, "Tigist Haile", "passenger2@busbook.et", "+251911300002", cancellationToken),
            await EnsureUserAsync(roles[UserRoles.Passenger].RoleId, "Mekdes Alemu", "passenger3@busbook.et", "+251911300003", cancellationToken),
            await EnsureUserAsync(roles[UserRoles.Passenger].RoleId, "Bereket Solomon", "passenger4@busbook.et", "+251911300004", cancellationToken),
            await EnsureUserAsync(roles[UserRoles.Passenger].RoleId, "Hanna Desta", "passenger5@busbook.et", "+251911300005", cancellationToken),
            await EnsureUserAsync(roles[UserRoles.Passenger].RoleId, "Samuel Mekonnen", "passenger6@busbook.et", "+251911300006", cancellationToken)
        };

        var driverUsers = new List<ScriptUser>
        {
            await EnsureUserAsync(roles[UserRoles.Driver].RoleId, "Getachew Assefa", "driver1@busbook.et", "+251911400001", cancellationToken),
            await EnsureUserAsync(roles[UserRoles.Driver].RoleId, "Tewodros Kassahun", "driver2@busbook.et", "+251911400002", cancellationToken),
            await EnsureUserAsync(roles[UserRoles.Driver].RoleId, "Fikadu Tilahun", "driver3@busbook.et", "+251911400003", cancellationToken),
            await EnsureUserAsync(roles[UserRoles.Driver].RoleId, "Kebede Worku", "driver4@busbook.et", "+251911400004", cancellationToken),
            await EnsureUserAsync(roles[UserRoles.Driver].RoleId, "Mulugeta Demissie", "driver5@busbook.et", "+251911400005", cancellationToken),
            await EnsureUserAsync(roles[UserRoles.Driver].RoleId, "Eshetu Berhanu", "driver6@busbook.et", "+251911400006", cancellationToken)
        };

        var drivers = new List<Driver>();
        foreach (var du in driverUsers)
        {
            drivers.Add(await EnsureDriverAsync(du.UserId, cancellationToken));
        }

        var routes = new List<RouteEntity>
        {
            await EnsureRouteAsync("Addis Ababa - Debre Berhan Express", "Addis Ababa", "Debre Berhan", 130m, 150, cancellationToken),
            await EnsureRouteAsync("Debre Berhan - Addis Ababa Express", "Debre Berhan", "Addis Ababa", 130m, 150, cancellationToken),
            await EnsureRouteAsync("Addis Ababa - Bahir Dar Highway", "Addis Ababa", "Bahir Dar", 565m, 540, cancellationToken),
            await EnsureRouteAsync("Addis Ababa - Hawassa Rift Valley", "Addis Ababa", "Hawassa", 275m, 270, cancellationToken),
            await EnsureRouteAsync("Addis Ababa - Adama Expressway", "Addis Ababa", "Adama", 100m, 90, cancellationToken),
            await EnsureRouteAsync("Addis Ababa - Gondar Heritage", "Addis Ababa", "Gondar", 730m, 660, cancellationToken)
        };

        var buses = new List<Bus>
        {
            await EnsureBusAsync("ET-AA-3011", "Selam Sky Coach 01", "Yutong ZK6122", "Yutong", 2023, "Luxury Coach", busLevels["Luxury"].BusLevelId, 49, "LIC-ET-3011", drivers[0].DriverId, cancellationToken),
            await EnsureBusAsync("ET-AA-3012", "Abay Business 02", "Higer KLQ6129", "Higer", 2022, "Coach", busLevels["Business"].BusLevelId, 45, "LIC-ET-3012", drivers[1].DriverId, cancellationToken),
            await EnsureBusAsync("ET-AA-3013", "Tana Express 03", "Yutong ZK6118", "Yutong", 2021, "Coach", busLevels["Semi-Luxury"].BusLevelId, 51, "LIC-ET-3013", drivers[2].DriverId, cancellationToken),
            await EnsureBusAsync("ET-AA-3014", "Hawassa Star 04", "Golden Dragon XML", "Golden Dragon", 2022, "Standard Coach", busLevels["Standard"].BusLevelId, 45, "LIC-ET-3014", drivers[3].DriverId, cancellationToken),
            await EnsureBusAsync("ET-AA-3015", "Adama Shuttle 05", "Toyota Coaster", "Toyota", 2023, "Mini-Bus", busLevels["Mini-Bus"].BusLevelId, 30, "LIC-ET-3015", drivers[4].DriverId, cancellationToken),
            await EnsureBusAsync("ET-AA-3016", "Gondar Royal 06", "King Long XMQ", "King Long", 2024, "Luxury Coach", busLevels["Luxury"].BusLevelId, 49, "LIC-ET-3016", drivers[5].DriverId, cancellationToken)
        };

        decimal[] fares = [260m, 260m, 1150m, 550m, 200m, 1450m];
        for (var i = 0; i < buses.Count; i++)
        {
            await EnsureDriverAssignmentAsync(drivers[i].DriverId, buses[i].BusId, routes[i].RouteId, fares[i], cancellationToken);
        }

        await EnsureLineupAsync(routes[0].RouteId, drivers[0].DriverId, 1, "Active", cancellationToken);
        await EnsureLineupAsync(routes[1].RouteId, drivers[1].DriverId, 1, "Active", cancellationToken);
        await EnsureLineupAsync(routes[2].RouteId, drivers[2].DriverId, 1, "Active", cancellationToken);
        await EnsureLineupAsync(routes[3].RouteId, drivers[3].DriverId, 1, "Waiting", cancellationToken);
        await EnsureLineupAsync(routes[4].RouteId, drivers[4].DriverId, 1, "Active", cancellationToken);
        await EnsureLineupAsync(routes[5].RouteId, drivers[5].DriverId, 1, "Waiting", cancellationToken);

        await SeedOperationalTransactionsAsync(admin, [officer1, officer2], passengers, driverUsers, drivers, routes, buses, fares, cancellationToken);
        logger.LogInformation("Demo operational seed completed successfully.");
    }

    private async Task<ScriptUser> EnsureUserAsync(short roleId, string fullName, string email, string phone, CancellationToken ct)
    {
        var existing = await context.Users.FirstOrDefaultAsync(u => u.Email.ToLower() == email.ToLower(), ct);
        if (existing is not null) return existing;

        var user = new ScriptUser
        {
            RoleId = roleId,
            FullName = fullName,
            Username = email,
            Email = email,
            PhoneNumber = phone,
            AccountStatus = "Active",
            CreatedAt = DateTime.UtcNow
        };
        user.PasswordHash = passwordHasher.HashPassword(user, DemoPassword);
        context.Users.Add(user);
        await context.SaveChangesAsync(ct);
        return user;
    }

    private async Task<Driver> EnsureDriverAsync(Guid userId, CancellationToken ct)
    {
        var existing = await context.Drivers.FirstOrDefaultAsync(d => d.UserId == userId, ct);
        if (existing is not null) return existing;

        var driver = new Driver { UserId = userId, DriverStatus = "Active", AssignedAt = DateTime.UtcNow };
        context.Drivers.Add(driver);
        await context.SaveChangesAsync(ct);
        return driver;
    }

    private async Task<RouteEntity> EnsureRouteAsync(string name, string origin, string destination, decimal distanceKm, int durationMin, CancellationToken ct)
    {
        var existing = await context.Routes.FirstOrDefaultAsync(r => r.Origin == origin && r.Destination == destination, ct);
        if (existing is not null) return existing;

        var route = new RouteEntity
        {
            RouteName = name,
            Origin = origin,
            Destination = destination,
            DistanceKm = distanceKm,
            EstimatedDurationMinutes = durationMin,
            Description = $"Scheduled intercity route from {origin} to {destination}",
            CreatedAt = DateTime.UtcNow
        };
        context.Routes.Add(route);
        await context.SaveChangesAsync(ct);
        return route;
    }

    private async Task<Bus> EnsureBusAsync(string plate, string name, string model, string manufacturer, short year, string busType, short levelId, int capacity, string license, Guid driverId, CancellationToken ct)
    {
        var existing = await context.Buses.FirstOrDefaultAsync(b => b.PlateNumber == plate, ct);
        if (existing is not null) return existing;

        var assignedDriverId = await context.Buses.AnyAsync(b => b.DriverId == driverId, ct) ? (Guid?)null : driverId;
        var bus = new Bus
        {
            BusLevelId = levelId,
            PlateNumber = plate,
            BusName = name,
            BusModel = model,
            Manufacturer = manufacturer,
            ManufacturerYear = year,
            BusType = busType,
            Status = "Available",
            CreatedAt = DateTime.UtcNow,
            SeatCapacity = capacity,
            LicenseNumber = license,
            LicenseExpiry = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(2)),
            DriverId = assignedDriverId
        };
        context.Buses.Add(bus);
        await context.SaveChangesAsync(ct);
        return bus;
    }

    private async Task EnsureDriverAssignmentAsync(Guid driverId, long busId, long routeId, decimal fare, CancellationToken ct)
    {
        var exists = await context.DriverAssignments.AnyAsync(a => a.DriverId == driverId || a.BusId == busId, ct);
        if (exists) return;

        context.DriverAssignments.Add(new DriverAssignment
        {
            DriverId = driverId,
            BusId = busId,
            RouteId = routeId,
            PricePerSeat = fare,
            AssignedAt = DateTime.UtcNow
        });
        await context.SaveChangesAsync(ct);
    }

    private async Task EnsureLineupAsync(long routeId, Guid driverId, int pos, string status, CancellationToken ct)
    {
        var exists = await context.DriverLineups.AnyAsync(l => l.RouteId == routeId && l.DriverId == driverId && l.Status != "Completed" && l.Status != "Cancelled", ct);
        if (exists) return;

        context.DriverLineups.Add(new DriverLineup
        {
            RouteId = routeId,
            DriverId = driverId,
            QueuePosition = pos,
            Status = status,
            EnteredAt = DateTime.UtcNow.AddMinutes(-30),
            PromotedAt = status == "Active" ? DateTime.UtcNow.AddMinutes(-15) : null
        });
        await context.SaveChangesAsync(ct);
    }
}
