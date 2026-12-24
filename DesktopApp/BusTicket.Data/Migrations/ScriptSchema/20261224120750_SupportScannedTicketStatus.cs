using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BusTicket.Data.Migrations.ScriptSchema
{
    /// <inheritdoc />
    public partial class SupportScannedTicketStatus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Tickets_Status",
                table: "Tickets");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tickets_Status",
                table: "Tickets",
                sql: "[ticket_status] IN ('Issued', 'Used', 'Scanned', 'Cancelled', 'Expired')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Tickets_Status",
                table: "Tickets");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tickets_Status",
                table: "Tickets",
                sql: "[ticket_status] IN ('Issued', 'Used', 'Cancelled', 'Expired')");
        }
    }
}
