using System.Reflection;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed class DatabaseBootstrapper(string connectionString)
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var check = connection.CreateCommand())
        {
            check.CommandText = """
                SELECT CASE WHEN
                    OBJECT_ID('dbo.Buses', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.Routes', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.DriverAssignments', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.Trips', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.SeatReservations', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.SeatOccupancies', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.Tickets', 'U') IS NOT NULL
                THEN 1 ELSE 0 END;
                """;
            if (Convert.ToInt32(await check.ExecuteScalarAsync(cancellationToken)) == 1)
            {
                return;
            }
        }

        var assembly = Assembly.GetExecutingAssembly();
        await using var schemaStream = assembly.GetManifestResourceStream(
            "BusBooking.Api.Database.schema.sql")
            ?? throw new InvalidOperationException("The embedded database schema is missing.");
        using var reader = new StreamReader(schemaStream);
        var schema = await reader.ReadToEndAsync(cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = schema;
        command.CommandTimeout = 120;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
