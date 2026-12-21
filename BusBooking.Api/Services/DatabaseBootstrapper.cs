using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace BusBooking.Api.Services;

public sealed class DatabaseBootstrapper(string connectionString)
{
    public async Task InitializeAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        var hasCoreTables = false;
        await using (var check = connection.CreateCommand())
        {
            check.CommandText = """
                SELECT CASE WHEN
                    OBJECT_ID('dbo.Buses', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.Routes', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.DriverAssignments', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.Trips', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.TripSeats', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.Bookings', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.BookingSeats', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.Payments', 'U') IS NOT NULL AND
                    OBJECT_ID('dbo.Tickets', 'U') IS NOT NULL
                THEN 1 ELSE 0 END;
                """;
            hasCoreTables = Convert.ToInt32(await check.ExecuteScalarAsync(cancellationToken)) == 1;
        }

        if (!hasCoreTables)
        {
            var assembly = Assembly.GetExecutingAssembly();
            await using var schemaStream = assembly.GetManifestResourceStream(
                "BusBooking.Api.Database.schema.sql")
                ?? throw new InvalidOperationException("The embedded database schema is missing.");
            using var reader = new StreamReader(schemaStream);
            var schema = await reader.ReadToEndAsync(cancellationToken);

            var batches = Regex.Split(schema, @"^\s*GO\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline);
            foreach (var batch in batches)
            {
                var sqlText = batch.Trim();
                if (string.IsNullOrWhiteSpace(sqlText))
                {
                    continue;
                }

                await using var command = connection.CreateCommand();
                command.CommandText = sqlText;
                command.CommandTimeout = 120;
                await command.ExecuteNonQueryAsync(cancellationToken);
            }
        }

        await ApplyMigrationsAsync(connection, cancellationToken);
    }

    private static async Task ApplyMigrationsAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        const string migrationSql = """
            IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE role_name = 'LineupManager')
                INSERT INTO dbo.Roles (role_name, description) VALUES ('LineupManager', N'Driver Lineup Manager for station arrivals and route queue');

            IF NOT EXISTS (SELECT 1 FROM dbo.Roles WHERE role_name IN ('Admin', 'Administrator'))
                INSERT INTO dbo.Roles (role_name, description) VALUES ('Admin', N'System Administrator');

            IF OBJECT_ID('dbo.FK_Trips_DriverAssignment', 'F') IS NOT NULL
                ALTER TABLE dbo.Trips DROP CONSTRAINT FK_Trips_DriverAssignment;

            IF OBJECT_ID('dbo.Tickets', 'U') IS NOT NULL AND COL_LENGTH('dbo.Tickets', 'booking_seat_id') IS NOT NULL
            BEGIN
                DECLARE @sql NVARCHAR(MAX) = N'';
                SELECT @sql += N'ALTER TABLE ' + OBJECT_SCHEMA_NAME(parent_object_id) + '.' + OBJECT_NAME(parent_object_id) + ' DROP CONSTRAINT ' + name + ';'
                FROM sys.foreign_keys
                WHERE referenced_object_id = OBJECT_ID('dbo.Tickets') OR object_id = OBJECT_ID('dbo.Tickets');
                EXEC sp_executesql @sql;

                DROP TABLE dbo.Tickets;
            END;

            IF OBJECT_ID('dbo.Tickets', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Tickets (
                    ticket_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Tickets PRIMARY KEY,
                    booking_id bigint NOT NULL CONSTRAINT UQ_Tickets_Booking UNIQUE CONSTRAINT FK_Tickets_Bookings FOREIGN KEY REFERENCES dbo.Bookings(booking_id),
                    ticket_number varchar(30) NOT NULL CONSTRAINT UQ_Tickets_Number UNIQUE,
                    qr_code_token uniqueidentifier NOT NULL CONSTRAINT DF_Tickets_QRToken DEFAULT (newid()),
                    ticket_status varchar(20) NOT NULL CONSTRAINT DF_Tickets_Status DEFAULT 'Issued',
                    issued_at datetime2(0) NOT NULL CONSTRAINT DF_Tickets_IssuedAt DEFAULT (sysutcdatetime()),
                    used_at datetime2(0) NULL
                );
            END;

            IF OBJECT_ID('dbo.DriverLineups', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.DriverLineups (
                    lineup_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_DriverLineups PRIMARY KEY,
                    route_id bigint NOT NULL CONSTRAINT FK_DriverLineups_Routes FOREIGN KEY REFERENCES dbo.Routes(route_id),
                    driver_id uniqueidentifier NOT NULL CONSTRAINT FK_DriverLineups_Drivers FOREIGN KEY REFERENCES dbo.Drivers(driver_id),
                    queue_position int NOT NULL,
                    status varchar(20) NOT NULL CONSTRAINT DF_DriverLineups_Status DEFAULT 'Waiting',
                    entered_at datetime2(0) NOT NULL CONSTRAINT DF_DriverLineups_EnteredAt DEFAULT (sysutcdatetime()),
                    promoted_at datetime2(0) NULL,
                    completed_at datetime2(0) NULL
                );
            END;

            IF OBJECT_ID('dbo.Notifications', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Notifications (
                    notification_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Notifications PRIMARY KEY,
                    user_id uniqueidentifier NOT NULL CONSTRAINT FK_Notifications_Users FOREIGN KEY REFERENCES dbo.Users(user_id),
                    title nvarchar(100) NOT NULL,
                    message nvarchar(max) NOT NULL,
                    notification_type varchar(30) NOT NULL,
                    is_read bit NOT NULL CONSTRAINT DF_Notifications_IsRead DEFAULT (0),
                    related_trip_id bigint NULL,
                    created_at datetime2(0) NOT NULL CONSTRAINT DF_Notifications_CreatedAt DEFAULT (sysutcdatetime())
                );
            END
            ELSE IF COL_LENGTH('dbo.Notifications', 'related_trip_id') IS NULL
            BEGIN
                ALTER TABLE dbo.Notifications ADD related_trip_id bigint NULL;
            END;

            IF OBJECT_ID('dbo.Feedback', 'U') IS NULL
            BEGIN
                CREATE TABLE dbo.Feedback (
                    feedback_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_Feedback PRIMARY KEY,
                    user_id uniqueidentifier NOT NULL CONSTRAINT FK_Feedback_Users FOREIGN KEY REFERENCES dbo.Users(user_id),
                    trip_id bigint NULL CONSTRAINT FK_Feedback_Trips FOREIGN KEY REFERENCES dbo.Trips(trip_id),
                    recipient_user_id uniqueidentifier NULL CONSTRAINT FK_Feedback_RecipientUsers FOREIGN KEY REFERENCES dbo.Users(user_id),
                    recipient_role varchar(30) NULL,
                    sender_role varchar(30) NULL,
                    subject nvarchar(120) NULL,
                    rating smallint NOT NULL CONSTRAINT CK_Feedback_Rating CHECK (rating >= 1 AND rating <= 5),
                    comment nvarchar(max) NULL,
                    created_at datetime2(0) NOT NULL CONSTRAINT DF_Feedback_CreatedAt DEFAULT (sysutcdatetime())
                );
            END
            ELSE
            BEGIN
                IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE object_id = OBJECT_ID('dbo.Feedback') AND name = 'trip_id' AND is_nullable = 0
                )
                    ALTER TABLE dbo.Feedback ALTER COLUMN trip_id bigint NULL;

                IF COL_LENGTH('dbo.Feedback', 'recipient_user_id') IS NULL
                    ALTER TABLE dbo.Feedback ADD recipient_user_id uniqueidentifier NULL
                        CONSTRAINT FK_Feedback_RecipientUsers FOREIGN KEY REFERENCES dbo.Users(user_id);

                IF COL_LENGTH('dbo.Feedback', 'recipient_role') IS NULL
                    ALTER TABLE dbo.Feedback ADD recipient_role varchar(30) NULL;

                IF COL_LENGTH('dbo.Feedback', 'sender_role') IS NULL
                    ALTER TABLE dbo.Feedback ADD sender_role varchar(30) NULL;

                IF COL_LENGTH('dbo.Feedback', 'subject') IS NULL
                    ALTER TABLE dbo.Feedback ADD subject nvarchar(120) NULL;
            END;
            """;

        await using var command = connection.CreateCommand();
        command.CommandText = migrationSql;
        command.CommandTimeout = 120;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
