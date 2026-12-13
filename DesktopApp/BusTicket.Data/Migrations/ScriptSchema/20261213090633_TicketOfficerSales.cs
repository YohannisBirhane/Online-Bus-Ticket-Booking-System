using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BusTicket.Data.Migrations.ScriptSchema
{
    /// <inheritdoc />
    public partial class TicketOfficerSales : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "issued_by_user_id",
                table: "Tickets",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "recorded_by_user_id",
                table: "Payments",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Tickets_IssuedBy",
                table: "Tickets",
                columns: new[] { "issued_by_user_id", "issued_at" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_RecordedBy",
                table: "Payments",
                columns: new[] { "recorded_by_user_id", "created_at" });

            migrationBuilder.AddForeignKey(
                name: "FK_Payments_RecordedByUsers",
                table: "Payments",
                column: "recorded_by_user_id",
                principalTable: "Users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_Tickets_IssuedByUsers",
                table: "Tickets",
                column: "issued_by_user_id",
                principalTable: "Users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Payments_RecordedByUsers",
                table: "Payments");

            migrationBuilder.DropForeignKey(
                name: "FK_Tickets_IssuedByUsers",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_Tickets_IssuedBy",
                table: "Tickets");

            migrationBuilder.DropIndex(
                name: "IX_Payments_RecordedBy",
                table: "Payments");

            migrationBuilder.DropColumn(
                name: "issued_by_user_id",
                table: "Tickets");

            migrationBuilder.DropColumn(
                name: "recorded_by_user_id",
                table: "Payments");
        }
    }
}
