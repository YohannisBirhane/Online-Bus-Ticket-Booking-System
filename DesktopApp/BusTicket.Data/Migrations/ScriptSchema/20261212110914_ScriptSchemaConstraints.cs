using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace BusTicket.Data.Migrations.ScriptSchema
{
    /// <inheritdoc />
    public partial class ScriptSchemaConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_Users_Status",
                table: "Users",
                sql: "[account_status] IN ('Active', 'Inactive', 'Suspended', 'Pending')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TripSeats_Status",
                table: "TripSeats",
                sql: "[seat_status] IN ('Available', 'Held', 'Booked', 'Blocked')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Trips_Status",
                table: "Trips",
                sql: "[trip_status] IN ('Scheduled', 'Boarding', 'Started', 'Delayed', 'Completed', 'Cancelled', 'Archived')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Trips_Time",
                table: "Trips",
                sql: "[departure_time] < [expected_arrival]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TicketScans_Result",
                table: "TicketScans",
                sql: "[scan_result] IN ('Valid', 'Invalid', 'AlreadyUsed', 'Cancelled', 'Unpaid', 'WrongTrip')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Tickets_Status",
                table: "Tickets",
                sql: "[ticket_status] IN ('Issued', 'Used', 'Cancelled', 'Expired')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Routes_Distance",
                table: "Routes",
                sql: "[distance_km] IS NULL OR [distance_km] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Routes_Duration",
                table: "Routes",
                sql: "[estimated_duration_minutes] IS NULL OR [estimated_duration_minutes] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Routes_Locations",
                table: "Routes",
                sql: "[origin] <> [destination]");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Amount",
                table: "Payments",
                sql: "[amount] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Payments_Status",
                table: "Payments",
                sql: "[payment_status] IN ('Initiated', 'Pending', 'Successful', 'Failed', 'Cancelled', 'Refunded')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Feedback_Rating",
                table: "Feedback",
                sql: "[rating] >= 1 AND [rating] <= 5");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Drivers_Status",
                table: "Drivers",
                sql: "[driver_status] IN ('Active', 'Inactive', 'Suspended')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_DriverAssignments_Price",
                table: "DriverAssignments",
                sql: "[price_per_seat] > 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Buses_SeatCapacity",
                table: "Buses",
                sql: "[seat_capacity] >= 1 AND [seat_capacity] <= 200");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Buses_Status",
                table: "Buses",
                sql: "[status] IN ('Available', 'Maintenance', 'Inactive')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Buses_Year",
                table: "Buses",
                sql: "[manufacturer_year] IS NULL OR ([manufacturer_year] >= 1900 AND [manufacturer_year] <= 2100)");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BookingSeats_Price",
                table: "BookingSeats",
                sql: "[seat_price] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_BookingSeats_Status",
                table: "BookingSeats",
                sql: "[booking_seat_status] IN ('Reserved', 'Confirmed', 'Cancelled', 'Expired')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bookings_Amount",
                table: "Bookings",
                sql: "[total_amount] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Bookings_Status",
                table: "Bookings",
                sql: "[booking_status] IN ('Pending', 'AwaitingPayment', 'Confirmed', 'Cancelled', 'Expired')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Users_Status",
                table: "Users");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TripSeats_Status",
                table: "TripSeats");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Trips_Status",
                table: "Trips");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Trips_Time",
                table: "Trips");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TicketScans_Result",
                table: "TicketScans");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Tickets_Status",
                table: "Tickets");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Routes_Distance",
                table: "Routes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Routes_Duration",
                table: "Routes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Routes_Locations",
                table: "Routes");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Amount",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Payments_Status",
                table: "Payments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Feedback_Rating",
                table: "Feedback");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Drivers_Status",
                table: "Drivers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_DriverAssignments_Price",
                table: "DriverAssignments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Buses_SeatCapacity",
                table: "Buses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Buses_Status",
                table: "Buses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Buses_Year",
                table: "Buses");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BookingSeats_Price",
                table: "BookingSeats");

            migrationBuilder.DropCheckConstraint(
                name: "CK_BookingSeats_Status",
                table: "BookingSeats");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Bookings_Amount",
                table: "Bookings");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Bookings_Status",
                table: "Bookings");
        }
    }
}
