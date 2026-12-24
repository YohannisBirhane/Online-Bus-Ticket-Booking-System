using BusTicketBooking.API.DTOs;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using ScriptUser = BusTicket.Data.Entities.ScriptSchema.User;

namespace BusTicketBooking.API.Services;

public sealed class BookingConflictException(string message) : Exception(message);

public sealed class BookingForbiddenException(string message) : Exception(message);

public sealed class BookingNotFoundException(string message) : Exception(message);

public sealed partial class MobileBookingService(
    IConfiguration configuration,
    IPasswordHasher<ScriptUser> passwordHasher,
    IChapaPaymentService chapaPaymentService,
    ILogger<MobileBookingService> logger) : IMobileBookingService
{
    private static readonly TimeSpan SeatHoldDuration = TimeSpan.FromMinutes(1);

    private readonly string _connectionString = configuration.GetConnectionString("DefaultConnection")
        ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

    private async Task<SqlConnection> OpenConnectionAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    public async Task<IReadOnlyList<RouteOptionResponse>> GetRoutesAsync(
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        return await LoadRouteOptionsAsync(connection, null, cancellationToken);
    }

    private static async Task ExpirePendingReservationsAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = """
            UPDATE dbo.TripSeats
            SET seat_status = 'Available', hold_expires_at = NULL
            WHERE seat_status = 'Held' AND hold_expires_at <= SYSUTCDATETIME();

            UPDATE dbo.BookingSeats
            SET booking_seat_status = 'Expired'
            WHERE booking_seat_status = 'Reserved' AND trip_seat_id IN (
                SELECT trip_seat_id FROM dbo.TripSeats WHERE seat_status = 'Available'
            );

            UPDATE dbo.Bookings
            SET booking_status = 'Expired', updated_at = SYSUTCDATETIME()
            WHERE booking_status IN ('Pending', 'AwaitingPayment') AND booking_id IN (
                SELECT booking_id FROM dbo.BookingSeats WHERE booking_seat_status = 'Expired'
            );
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
