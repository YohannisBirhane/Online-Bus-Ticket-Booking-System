using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BusTicket.Data.Migrations.ScriptSchema
{
    /// <inheritdoc />
    public partial class ScriptSchemaInitial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BusLevels",
                columns: table => new
                {
                    bus_level_id = table.Column<short>(type: "smallint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    level_name = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusLevels", x => x.bus_level_id);
                });

            migrationBuilder.CreateTable(
                name: "Roles",
                columns: table => new
                {
                    role_id = table.Column<short>(type: "smallint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    role_name = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    description = table.Column<string>(type: "nvarchar(250)", maxLength: 250, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Roles", x => x.role_id);
                });

            migrationBuilder.CreateTable(
                name: "Routes",
                columns: table => new
                {
                    route_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    route_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    origin = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    destination = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    distance_km = table.Column<decimal>(type: "decimal(10,2)", nullable: true),
                    estimated_duration_minutes = table.Column<int>(type: "int", nullable: true),
                    description = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Routes", x => x.route_id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    user_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "(newsequentialid())"),
                    role_id = table.Column<short>(type: "smallint", nullable: false),
                    full_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    email = table.Column<string>(type: "varchar(254)", unicode: false, maxLength: 254, nullable: false),
                    password_hash = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                    phone_number = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    profile_image = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    account_status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Active"),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.user_id);
                    table.ForeignKey(
                        name: "FK_Users_Roles",
                        column: x => x.role_id,
                        principalTable: "Roles",
                        principalColumn: "role_id");
                });

            migrationBuilder.CreateTable(
                name: "Drivers",
                columns: table => new
                {
                    driver_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "(newsequentialid())"),
                    user_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    driver_status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Active"),
                    assigned_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Drivers", x => x.driver_id);
                    table.ForeignKey(
                        name: "FK_Drivers_Users",
                        column: x => x.user_id,
                        principalTable: "Users",
                        principalColumn: "user_id");
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                columns: table => new
                {
                    notification_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    message = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    notification_type = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    is_read = table.Column<bool>(type: "bit", nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.notification_id);
                    table.ForeignKey(
                        name: "FK_Notifications_Users",
                        column: x => x.user_id,
                        principalTable: "Users",
                        principalColumn: "user_id");
                });

            migrationBuilder.CreateTable(
                name: "Buses",
                columns: table => new
                {
                    bus_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    bus_level_id = table.Column<short>(type: "smallint", nullable: false),
                    plate_number = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    bus_name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    bus_model = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true),
                    manufacturer = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true),
                    manufacturer_year = table.Column<short>(type: "smallint", nullable: true),
                    bus_type = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true),
                    status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Available"),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())"),
                    seat_capacity = table.Column<int>(type: "int", nullable: false, defaultValue: 1)
                        .Annotation("Relational:DefaultConstraintName", "DF_Buses_SeatCapacity"),
                    license_number = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: true),
                    license_expiry = table.Column<DateOnly>(type: "date", nullable: true),
                    driver_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Buses", x => x.bus_id);
                    table.UniqueConstraint("AK_Buses_driver_id_bus_id", x => new { x.driver_id, x.bus_id });
                    table.ForeignKey(
                        name: "FK_Buses_BusLevels",
                        column: x => x.bus_level_id,
                        principalTable: "BusLevels",
                        principalColumn: "bus_level_id");
                    table.ForeignKey(
                        name: "FK_Buses_Drivers",
                        column: x => x.driver_id,
                        principalTable: "Drivers",
                        principalColumn: "driver_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DriverAssignments",
                columns: table => new
                {
                    assignment_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    driver_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    bus_id = table.Column<long>(type: "bigint", nullable: false),
                    route_id = table.Column<long>(type: "bigint", nullable: false),
                    price_per_seat = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    assigned_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())")
                        .Annotation("Relational:DefaultConstraintName", "DF_DriverAssignments_AssignedAt")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DriverAssignments", x => x.assignment_id);
                    table.UniqueConstraint("AK_DriverAssignments_driver_id_bus_id_route_id", x => new { x.driver_id, x.bus_id, x.route_id });
                    table.ForeignKey(
                        name: "FK_DriverAssignments_BusDriver",
                        columns: x => new { x.driver_id, x.bus_id },
                        principalTable: "Buses",
                        principalColumns: new[] { "driver_id", "bus_id" });
                    table.ForeignKey(
                        name: "FK_DriverAssignments_Buses",
                        column: x => x.bus_id,
                        principalTable: "Buses",
                        principalColumn: "bus_id");
                    table.ForeignKey(
                        name: "FK_DriverAssignments_Drivers",
                        column: x => x.driver_id,
                        principalTable: "Drivers",
                        principalColumn: "driver_id");
                    table.ForeignKey(
                        name: "FK_DriverAssignments_Routes",
                        column: x => x.route_id,
                        principalTable: "Routes",
                        principalColumn: "route_id");
                });

            migrationBuilder.CreateTable(
                name: "Trips",
                columns: table => new
                {
                    trip_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    route_id = table.Column<long>(type: "bigint", nullable: false),
                    bus_id = table.Column<long>(type: "bigint", nullable: false),
                    driver_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    created_by = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    departure_time = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false),
                    expected_arrival = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false),
                    actual_departure = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    actual_arrival = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    trip_status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Scheduled"),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Trips", x => x.trip_id);
                    table.ForeignKey(
                        name: "FK_Trips_Buses",
                        column: x => x.bus_id,
                        principalTable: "Buses",
                        principalColumn: "bus_id");
                    table.ForeignKey(
                        name: "FK_Trips_DriverAssignment",
                        columns: x => new { x.driver_id, x.bus_id, x.route_id },
                        principalTable: "DriverAssignments",
                        principalColumns: new[] { "driver_id", "bus_id", "route_id" });
                    table.ForeignKey(
                        name: "FK_Trips_Drivers",
                        column: x => x.driver_id,
                        principalTable: "Drivers",
                        principalColumn: "driver_id");
                    table.ForeignKey(
                        name: "FK_Trips_Routes",
                        column: x => x.route_id,
                        principalTable: "Routes",
                        principalColumn: "route_id");
                    table.ForeignKey(
                        name: "FK_Trips_Users",
                        column: x => x.created_by,
                        principalTable: "Users",
                        principalColumn: "user_id");
                });

            migrationBuilder.CreateTable(
                name: "Bookings",
                columns: table => new
                {
                    booking_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    booking_reference = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    passenger_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    trip_id = table.Column<long>(type: "bigint", nullable: false),
                    booking_status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Pending"),
                    total_amount = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    booked_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())"),
                    updated_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bookings", x => x.booking_id);
                    table.ForeignKey(
                        name: "FK_Bookings_Passengers",
                        column: x => x.passenger_id,
                        principalTable: "Users",
                        principalColumn: "user_id");
                    table.ForeignKey(
                        name: "FK_Bookings_Trips",
                        column: x => x.trip_id,
                        principalTable: "Trips",
                        principalColumn: "trip_id");
                });

            migrationBuilder.CreateTable(
                name: "Feedback",
                columns: table => new
                {
                    feedback_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    trip_id = table.Column<long>(type: "bigint", nullable: false),
                    rating = table.Column<short>(type: "smallint", nullable: false),
                    comment = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Feedback", x => x.feedback_id);
                    table.ForeignKey(
                        name: "FK_Feedback_Trips",
                        column: x => x.trip_id,
                        principalTable: "Trips",
                        principalColumn: "trip_id");
                    table.ForeignKey(
                        name: "FK_Feedback_Users",
                        column: x => x.user_id,
                        principalTable: "Users",
                        principalColumn: "user_id");
                });

            migrationBuilder.CreateTable(
                name: "TripSeats",
                columns: table => new
                {
                    trip_seat_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    trip_id = table.Column<long>(type: "bigint", nullable: false),
                    seat_status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Available"),
                    hold_expires_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    seat_number = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TripSeats", x => x.trip_seat_id);
                    table.ForeignKey(
                        name: "FK_TripSeats_Trips",
                        column: x => x.trip_id,
                        principalTable: "Trips",
                        principalColumn: "trip_id");
                });

            migrationBuilder.CreateTable(
                name: "Payments",
                columns: table => new
                {
                    payment_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    booking_id = table.Column<long>(type: "bigint", nullable: false),
                    payment_provider = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    transaction_reference = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    amount = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    currency = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false, defaultValue: "ETB"),
                    payment_status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Pending"),
                    paid_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Payments", x => x.payment_id);
                    table.ForeignKey(
                        name: "FK_Payments_Bookings",
                        column: x => x.booking_id,
                        principalTable: "Bookings",
                        principalColumn: "booking_id");
                });

            migrationBuilder.CreateTable(
                name: "BookingSeats",
                columns: table => new
                {
                    booking_seat_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    booking_id = table.Column<long>(type: "bigint", nullable: false),
                    trip_seat_id = table.Column<long>(type: "bigint", nullable: false),
                    seat_price = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    booking_seat_status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Reserved"),
                    created_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingSeats", x => x.booking_seat_id);
                    table.ForeignKey(
                        name: "FK_BookingSeats_Bookings",
                        column: x => x.booking_id,
                        principalTable: "Bookings",
                        principalColumn: "booking_id");
                    table.ForeignKey(
                        name: "FK_BookingSeats_TripSeats",
                        column: x => x.trip_seat_id,
                        principalTable: "TripSeats",
                        principalColumn: "trip_seat_id");
                });

            migrationBuilder.CreateTable(
                name: "Tickets",
                columns: table => new
                {
                    ticket_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    booking_seat_id = table.Column<long>(type: "bigint", nullable: false),
                    ticket_number = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    qr_code_token = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "(newid())"),
                    ticket_status = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false, defaultValue: "Issued"),
                    issued_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())"),
                    used_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tickets", x => x.ticket_id);
                    table.ForeignKey(
                        name: "FK_Tickets_BookingSeats",
                        column: x => x.booking_seat_id,
                        principalTable: "BookingSeats",
                        principalColumn: "booking_seat_id");
                });

            migrationBuilder.CreateTable(
                name: "TicketScans",
                columns: table => new
                {
                    scan_id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ticket_id = table.Column<long>(type: "bigint", nullable: false),
                    scanned_by = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    scan_result = table.Column<string>(type: "varchar(20)", unicode: false, maxLength: 20, nullable: false),
                    scanned_at = table.Column<DateTime>(type: "datetime2(0)", precision: 0, nullable: false, defaultValueSql: "(sysutcdatetime())")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TicketScans", x => x.scan_id);
                    table.ForeignKey(
                        name: "FK_TicketScans_Tickets",
                        column: x => x.ticket_id,
                        principalTable: "Tickets",
                        principalColumn: "ticket_id");
                    table.ForeignKey(
                        name: "FK_TicketScans_Users",
                        column: x => x.scanned_by,
                        principalTable: "Users",
                        principalColumn: "user_id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_Passenger",
                table: "Bookings",
                columns: new[] { "passenger_id", "booked_at" });

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_trip_id",
                table: "Bookings",
                column: "trip_id");

            migrationBuilder.CreateIndex(
                name: "UQ_Bookings_Reference",
                table: "Bookings",
                column: "booking_reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BookingSeats_booking_id",
                table: "BookingSeats",
                column: "booking_id");

            migrationBuilder.CreateIndex(
                name: "UX_BookingSeats_Active_TripSeat",
                table: "BookingSeats",
                column: "trip_seat_id",
                unique: true,
                filter: "([booking_seat_status] IN ('Reserved', 'Confirmed'))");

            migrationBuilder.CreateIndex(
                name: "IX_Buses_bus_level_id",
                table: "Buses",
                column: "bus_level_id");

            migrationBuilder.CreateIndex(
                name: "UQ_Buses_DriverBus",
                table: "Buses",
                columns: new[] { "driver_id", "bus_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Buses_Plate",
                table: "Buses",
                column: "plate_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_Buses_Driver",
                table: "Buses",
                column: "driver_id",
                unique: true,
                filter: "([driver_id] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "UX_Buses_License",
                table: "Buses",
                column: "license_number",
                unique: true,
                filter: "([license_number] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "UQ_BusLevels_Name",
                table: "BusLevels",
                column: "level_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DriverAssignments_route_id",
                table: "DriverAssignments",
                column: "route_id");

            migrationBuilder.CreateIndex(
                name: "UQ_DriverAssignments_Bus",
                table: "DriverAssignments",
                column: "bus_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_DriverAssignments_Driver",
                table: "DriverAssignments",
                column: "driver_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_DriverAssignments_DriverBusRoute",
                table: "DriverAssignments",
                columns: new[] { "driver_id", "bus_id", "route_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Drivers_User",
                table: "Drivers",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Feedback_trip_id",
                table: "Feedback",
                column: "trip_id");

            migrationBuilder.CreateIndex(
                name: "IX_Feedback_user_id",
                table: "Feedback",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_User",
                table: "Notifications",
                columns: new[] { "user_id", "is_read", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_Payments_Booking",
                table: "Payments",
                columns: new[] { "booking_id", "payment_status" });

            migrationBuilder.CreateIndex(
                name: "UX_Payments_TransactionReference",
                table: "Payments",
                column: "transaction_reference",
                unique: true,
                filter: "([transaction_reference] IS NOT NULL)");

            migrationBuilder.CreateIndex(
                name: "UQ_Roles_Name",
                table: "Roles",
                column: "role_name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Tickets_BookingSeat",
                table: "Tickets",
                column: "booking_seat_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Tickets_Number",
                table: "Tickets",
                column: "ticket_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_Tickets_QRToken",
                table: "Tickets",
                column: "qr_code_token",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TicketScans_scanned_by",
                table: "TicketScans",
                column: "scanned_by");

            migrationBuilder.CreateIndex(
                name: "UX_TicketScans_OneValidScan",
                table: "TicketScans",
                column: "ticket_id",
                unique: true,
                filter: "([scan_result]='Valid')");

            migrationBuilder.CreateIndex(
                name: "IX_Trips_bus_id",
                table: "Trips",
                column: "bus_id");

            migrationBuilder.CreateIndex(
                name: "IX_Trips_created_by",
                table: "Trips",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_Trips_Driver",
                table: "Trips",
                columns: new[] { "driver_id", "departure_time" });

            migrationBuilder.CreateIndex(
                name: "IX_Trips_driver_id_bus_id_route_id",
                table: "Trips",
                columns: new[] { "driver_id", "bus_id", "route_id" });

            migrationBuilder.CreateIndex(
                name: "IX_Trips_Search",
                table: "Trips",
                columns: new[] { "route_id", "departure_time", "trip_status" });

            migrationBuilder.CreateIndex(
                name: "UQ_Trips_Trip_Bus",
                table: "Trips",
                columns: new[] { "trip_id", "bus_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_TripSeats_Trip_SeatNumber",
                table: "TripSeats",
                columns: new[] { "trip_id", "seat_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_role_id",
                table: "Users",
                column: "role_id");

            migrationBuilder.CreateIndex(
                name: "UQ_Users_Email",
                table: "Users",
                column: "email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Feedback");

            migrationBuilder.DropTable(
                name: "Notifications");

            migrationBuilder.DropTable(
                name: "Payments");

            migrationBuilder.DropTable(
                name: "TicketScans");

            migrationBuilder.DropTable(
                name: "Tickets");

            migrationBuilder.DropTable(
                name: "BookingSeats");

            migrationBuilder.DropTable(
                name: "Bookings");

            migrationBuilder.DropTable(
                name: "TripSeats");

            migrationBuilder.DropTable(
                name: "Trips");

            migrationBuilder.DropTable(
                name: "DriverAssignments");

            migrationBuilder.DropTable(
                name: "Buses");

            migrationBuilder.DropTable(
                name: "Routes");

            migrationBuilder.DropTable(
                name: "BusLevels");

            migrationBuilder.DropTable(
                name: "Drivers");

            migrationBuilder.DropTable(
                name: "Users");

            migrationBuilder.DropTable(
                name: "Roles");
        }
    }
}
