using BusTicket.Data.Context.ScriptSchema;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace BusTicketBooking.API.Services;

public sealed class ScriptDbContextFactory : IDesignTimeDbContextFactory<ScriptDbContext>
{
    public ScriptDbContext CreateDbContext(string[] args)
    {
        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Development";
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json")
            .AddJsonFile($"appsettings.{environment}.json", optional: true)
            .AddEnvironmentVariables()
            .Build();
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is missing.");

        var options = new DbContextOptionsBuilder<ScriptDbContext>()
            .UseSqlServer(connectionString)
            .Options;
        return new ScriptDbContext(options);
    }
}
