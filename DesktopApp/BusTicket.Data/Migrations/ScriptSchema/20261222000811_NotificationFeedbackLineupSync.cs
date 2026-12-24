using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BusTicket.Data.Migrations.ScriptSchema
{
    /// <inheritdoc />
    public partial class NotificationFeedbackLineupSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF COL_LENGTH('dbo.Notifications', 'related_trip_id') IS NULL
                    ALTER TABLE dbo.Notifications ADD related_trip_id bigint NULL;

                IF EXISTS (
                    SELECT 1 FROM sys.columns
                    WHERE object_id = OBJECT_ID('dbo.Feedback') AND name = 'trip_id' AND is_nullable = 0
                )
                    ALTER TABLE dbo.Feedback ALTER COLUMN trip_id bigint NULL;

                IF COL_LENGTH('dbo.Feedback', 'recipient_role') IS NULL
                    ALTER TABLE dbo.Feedback ADD recipient_role varchar(30) NULL;

                IF COL_LENGTH('dbo.Feedback', 'recipient_user_id') IS NULL
                    ALTER TABLE dbo.Feedback ADD recipient_user_id uniqueidentifier NULL;

                IF COL_LENGTH('dbo.Feedback', 'sender_role') IS NULL
                    ALTER TABLE dbo.Feedback ADD sender_role varchar(30) NULL;

                IF COL_LENGTH('dbo.Feedback', 'subject') IS NULL
                    ALTER TABLE dbo.Feedback ADD subject nvarchar(120) NULL;

                IF OBJECT_ID('dbo.DriverLineups', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.DriverLineups (
                        lineup_id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_DriverLineups PRIMARY KEY,
                        route_id bigint NOT NULL CONSTRAINT FK_DriverLineups_Routes FOREIGN KEY REFERENCES dbo.Routes(route_id),
                        driver_id uniqueidentifier NOT NULL CONSTRAINT FK_DriverLineups_Drivers FOREIGN KEY REFERENCES dbo.Drivers(driver_id),
                        queue_position int NOT NULL,
                        status varchar(20) NOT NULL CONSTRAINT DF_DriverLineups_Status DEFAULT ('Waiting'),
                        entered_at datetime2(0) NOT NULL CONSTRAINT DF_DriverLineups_EnteredAt DEFAULT (sysutcdatetime()),
                        promoted_at datetime2(0) NULL,
                        completed_at datetime2(0) NULL
                    );
                END;

                IF NOT EXISTS (
                    SELECT 1 FROM sys.indexes
                    WHERE object_id = OBJECT_ID('dbo.Feedback') AND name = 'IX_Feedback_recipient_user_id'
                )
                    CREATE INDEX IX_Feedback_recipient_user_id ON dbo.Feedback (recipient_user_id);

                IF NOT EXISTS (
                    SELECT 1 FROM sys.indexes
                    WHERE object_id = OBJECT_ID('dbo.DriverLineups') AND name = 'IX_DriverLineups_driver_id'
                )
                    CREATE INDEX IX_DriverLineups_driver_id ON dbo.DriverLineups (driver_id);

                IF NOT EXISTS (
                    SELECT 1 FROM sys.indexes
                    WHERE object_id = OBJECT_ID('dbo.DriverLineups') AND name = 'IX_DriverLineups_route_id'
                )
                    CREATE INDEX IX_DriverLineups_route_id ON dbo.DriverLineups (route_id);

                IF OBJECT_ID('dbo.FK_Feedback_RecipientUsers', 'F') IS NULL
                    ALTER TABLE dbo.Feedback
                    ADD CONSTRAINT FK_Feedback_RecipientUsers FOREIGN KEY (recipient_user_id) REFERENCES dbo.Users(user_id);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Feedback_RecipientUsers",
                table: "Feedback");

            migrationBuilder.DropTable(
                name: "DriverLineups");

            migrationBuilder.DropIndex(
                name: "IX_Feedback_recipient_user_id",
                table: "Feedback");

            migrationBuilder.DropColumn(
                name: "related_trip_id",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "recipient_role",
                table: "Feedback");

            migrationBuilder.DropColumn(
                name: "recipient_user_id",
                table: "Feedback");

            migrationBuilder.DropColumn(
                name: "sender_role",
                table: "Feedback");

            migrationBuilder.DropColumn(
                name: "subject",
                table: "Feedback");

            migrationBuilder.AlterColumn<long>(
                name: "trip_id",
                table: "Feedback",
                type: "bigint",
                nullable: false,
                defaultValue: 0L,
                oldClrType: typeof(long),
                oldType: "bigint",
                oldNullable: true);
        }
    }
}
