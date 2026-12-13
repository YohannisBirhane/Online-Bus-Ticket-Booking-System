using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BusTicket.Data.Migrations.ScriptSchema
{
    /// <inheritdoc />
    public partial class DriverManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "username",
                table: "Users",
                type: "varchar(254)",
                unicode: false,
                maxLength: 254,
                nullable: true);

            migrationBuilder.Sql(
                "UPDATE [Users] SET [username] = [email] WHERE [username] IS NULL;");

            migrationBuilder.AlterColumn<string>(
                name: "username",
                table: "Users",
                type: "varchar(254)",
                unicode: false,
                maxLength: 254,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(254)",
                oldUnicode: false,
                oldMaxLength: 254,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "license_category",
                table: "Drivers",
                type: "varchar(50)",
                unicode: false,
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "license_number",
                table: "Drivers",
                type: "varchar(50)",
                unicode: false,
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Users_Username",
                table: "Users",
                column: "username",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Drivers_LicenseNumber",
                table: "Drivers",
                column: "license_number",
                unique: true,
                filter: "[license_number] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UQ_Users_Username",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "UQ_Drivers_LicenseNumber",
                table: "Drivers");

            migrationBuilder.DropColumn(
                name: "username",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "license_category",
                table: "Drivers");

            migrationBuilder.DropColumn(
                name: "license_number",
                table: "Drivers");
        }
    }
}
