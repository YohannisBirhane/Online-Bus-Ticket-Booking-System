using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BusTicket.Data.Migrations.ScriptSchema
{
    /// <inheritdoc />
    public partial class SystemSettingsExtension : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "permissions",
                table: "Roles",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "SystemSettings",
                columns: table => new
                {
                    setting_id = table.Column<int>(type: "int", nullable: false),
                    system_name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    system_logo_path = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    contact_email = table.Column<string>(type: "varchar(254)", unicode: false, maxLength: 254, nullable: false),
                    contact_phone = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    contact_address = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: false),
                    allow_ticket_cancellation = table.Column<bool>(type: "bit", nullable: false),
                    cancellation_notice_hours = table.Column<int>(type: "int", nullable: false),
                    refund_fee_percent = table.Column<decimal>(type: "decimal(5,2)", nullable: false),
                    seat_hold_minutes = table.Column<int>(type: "int", nullable: false),
                    max_seats_per_booking = table.Column<int>(type: "int", nullable: false),
                    enable_cash_payments = table.Column<bool>(type: "bit", nullable: false),
                    enable_telebirr = table.Column<bool>(type: "bit", nullable: false),
                    enable_cbe_birr = table.Column<bool>(type: "bit", nullable: false),
                    enable_chapa = table.Column<bool>(type: "bit", nullable: false),
                    enable_card_payments = table.Column<bool>(type: "bit", nullable: false),
                    currency = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    payment_timeout_minutes = table.Column<int>(type: "int", nullable: false),
                    allow_refunds = table.Column<bool>(type: "bit", nullable: false),
                    enable_booking_notifications = table.Column<bool>(type: "bit", nullable: false),
                    enable_payment_notifications = table.Column<bool>(type: "bit", nullable: false),
                    enable_trip_delay_alerts = table.Column<bool>(type: "bit", nullable: false),
                    enable_driver_assignment_alerts = table.Column<bool>(type: "bit", nullable: false),
                    default_page_size = table.Column<int>(type: "int", nullable: false),
                    date_format = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    auto_archive_completed_trips = table.Column<bool>(type: "bit", nullable: false),
                    maintenance_mode = table.Column<bool>(type: "bit", nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())"),
                    updated_by_user_id = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemSettings", x => x.setting_id);
                    table.CheckConstraint("CK_SystemSettings_CancelHours", "[cancellation_notice_hours] BETWEEN 0 AND 72");
                    table.CheckConstraint("CK_SystemSettings_Hold", "[seat_hold_minutes] BETWEEN 5 AND 60");
                    table.CheckConstraint("CK_SystemSettings_MaxSeats", "[max_seats_per_booking] BETWEEN 1 AND 10");
                    table.CheckConstraint("CK_SystemSettings_PageSize", "[default_page_size] BETWEEN 10 AND 100");
                    table.CheckConstraint("CK_SystemSettings_PayTimeout", "[payment_timeout_minutes] BETWEEN 5 AND 60");
                    table.CheckConstraint("CK_SystemSettings_RefundFee", "[refund_fee_percent] >= 0 AND [refund_fee_percent] <= 50");
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "permissions",
                table: "Roles");
        }
    }
}
