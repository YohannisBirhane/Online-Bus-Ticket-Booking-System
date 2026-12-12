using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BusTicket.Data.Migrations.ScriptSchema
{
    /// <inheritdoc />
    public partial class CustomerInquiryExtension : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CustomerInquiries",
                columns: table => new
                {
                    inquiry_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    inquiry_code = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    passenger_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    contact_phone = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    category = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    subject = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    details = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    recorded_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())"),
                    attended_by = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    resolution_notes = table.Column<string>(type: "nvarchar(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CustomerInquiries", x => x.inquiry_id);
                });

            migrationBuilder.CreateIndex(
                name: "UQ_CustomerInquiries_Code",
                table: "CustomerInquiries",
                column: "inquiry_code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CustomerInquiries");
        }
    }
}
