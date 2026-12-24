using System.Data;
using BusTicketBooking.API.DTOs;
using Microsoft.Data.SqlClient;

namespace BusTicketBooking.API.Services;

public sealed partial class MobileBookingService
{
    public const string ChapaReturnUrl = "https://busbooking.local/chapa-return";

    public async Task<IReadOnlyList<PaymentMethodOptionResponse>> GetPassengerPaymentMethodsAsync(
        CancellationToken cancellationToken)
    {
        await using var connection = await OpenConnectionAsync(cancellationToken);
        var settings = await LoadChapaSettingsAsync(connection, cancellationToken);

        var options = new List<PaymentMethodOptionResponse>();
        if (settings.EnableTelebirr)
        {
            options.Add(new PaymentMethodOptionResponse(
                "TELEBIRR",
                "Telebirr",
                "Pay with your Telebirr wallet via Chapa"));
        }
        if (settings.EnableCbeBirr)
        {
            options.Add(new PaymentMethodOptionResponse(
                "CBE_BIRR",
                "CBE Birr",
                "Pay with CBE Birr mobile wallet via Chapa"));
        }
        if (settings.EnableChapa)
        {
            options.Add(new PaymentMethodOptionResponse(
                "MOBILE_BANKING",
                "Mobile Banking",
                "Pay with Ethiopian banks, M-Pesa, or card via Chapa"));
        }

        return options;
    }

    public async Task<InitializeChapaPaymentResponse> InitializeChapaPaymentAsync(
        Guid passengerId,
        IReadOnlyList<string> reservationIds,
        string? paymentMethod,
        CancellationToken cancellationToken)
    {
        var bookingIds = ParseBookingIds(reservationIds);
        await using var connection = await OpenConnectionAsync(cancellationToken);

        var settings = await LoadChapaSettingsAsync(connection, cancellationToken);
        var (providerName, preferredSlugs) = ResolveChapaPaymentMethod(paymentMethod, settings);

        var (firstName, lastName, email, phone) = await LoadPassengerContactAsync(connection, passengerId, cancellationToken);

        decimal totalAmount = 0m;
        var heldUntilUtc = DateTime.UtcNow.AddMinutes(Math.Max(5, settings.TimeoutMinutes));

        await using (var tx = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken))
        {
            try
            {
                await ExpirePendingReservationsAsync(connection, tx, cancellationToken);

                foreach (var bookingId in bookingIds)
                {
                    await using var cmd = connection.CreateCommand();
                    cmd.Transaction = tx;
                    cmd.CommandText = """
                        SELECT total_amount, booking_status
                        FROM dbo.Bookings WITH (UPDLOCK)
                        WHERE booking_id = @bookingId AND passenger_id = @passengerId;
                        """;
                    cmd.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                    cmd.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

                    await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
                    if (!await reader.ReadAsync(cancellationToken))
                    {
                        throw new BookingNotFoundException($"Reservation {bookingId} was not found.");
                    }

                    var amount = reader.GetDecimal(0);
                    var status = reader.GetString(1);
                    if (status != "Pending" && status != "AwaitingPayment")
                    {
                        throw new BookingConflictException("This reservation is no longer awaiting payment.");
                    }
                    totalAmount += amount;
                }

                foreach (var bookingId in bookingIds)
                {
                    await using var extendCmd = connection.CreateCommand();
                    extendCmd.Transaction = tx;
                    extendCmd.CommandText = """
                        UPDATE dbo.Bookings
                        SET booking_status = 'AwaitingPayment', updated_at = SYSUTCDATETIME()
                        WHERE booking_id = @bookingId;

                        UPDATE ts
                        SET ts.hold_expires_at = @heldUntil
                        FROM dbo.TripSeats ts
                        INNER JOIN dbo.BookingSeats bs ON bs.trip_seat_id = ts.trip_seat_id
                        WHERE bs.booking_id = @bookingId AND ts.seat_status = 'Held';
                        """;
                    extendCmd.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
                    extendCmd.Parameters.Add("@heldUntil", SqlDbType.DateTime2).Value = heldUntilUtc;
                    await extendCmd.ExecuteNonQueryAsync(cancellationToken);
                }

                await tx.CommitAsync(cancellationToken);
            }
            catch
            {
                await tx.RollbackAsync(cancellationToken);
                throw;
            }
        }

        // Chapa v2 limits merchant_reference to 20 characters; 18-char uppercase ref fits cleanly.
        var txRef = $"CHP{Guid.NewGuid():N}"[..18].ToUpperInvariant();
        var primaryBookingId = bookingIds[0];

        var chapaResult = await chapaPaymentService.InitializeHostedPaymentAsync(
            new ChapaInitializeRequest(
                totalAmount,
                settings.Currency,
                txRef,
                firstName,
                lastName,
                email,
                phone,
                $"{ChapaReturnUrl}?tx_ref={Uri.EscapeDataString(txRef)}",
                preferredSlugs),
            cancellationToken);

        await using (var insertPay = connection.CreateCommand())
        {
            insertPay.CommandText = """
                UPDATE dbo.Payments
                SET payment_status = 'Cancelled'
                WHERE booking_id = @bookingId AND payment_status IN ('Initiated', 'Pending');

                INSERT INTO dbo.Payments
                    (booking_id, payment_provider, transaction_reference, amount, currency, payment_status, created_at)
                VALUES
                    (@bookingId, @provider, @txRef, @amount, @currency, 'Pending', SYSUTCDATETIME());
                """;
            insertPay.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = primaryBookingId;
            insertPay.Parameters.Add("@provider", SqlDbType.VarChar, 30).Value = providerName;
            insertPay.Parameters.Add("@txRef", SqlDbType.VarChar, 100).Value = txRef;
            insertPay.Parameters.Add("@amount", SqlDbType.Decimal).Value = totalAmount;
            insertPay.Parameters.Add("@currency", SqlDbType.VarChar, 10).Value = settings.Currency;
            await insertPay.ExecuteNonQueryAsync(cancellationToken);
        }

        return new InitializeChapaPaymentResponse(
            txRef,
            chapaResult.CheckoutUrl,
            ChapaReturnUrl,
            totalAmount,
            new DateTimeOffset(DateTime.SpecifyKind(heldUntilUtc, DateTimeKind.Utc)));
    }

    public async Task<BatchReservationResponse> VerifyChapaPaymentAsync(
        Guid passengerId,
        string txRef,
        CancellationToken cancellationToken)
    {
        var cleanRef = txRef?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(cleanRef))
        {
            throw new ArgumentException("Transaction reference is required.");
        }

        await using var connection = await OpenConnectionAsync(cancellationToken);

        long bookingId;
        long tripId;
        decimal expectedAmount;
        string currentPaymentStatus;
        string plateNumber;
        string origin;
        string destination;

        await using (var lookup = connection.CreateCommand())
        {
            lookup.CommandText = """
                SELECT TOP (1) p.booking_id, b.trip_id, p.amount, p.payment_status, bus.plate_number, r.origin, r.destination
                FROM dbo.Payments p
                INNER JOIN dbo.Bookings b ON b.booking_id = p.booking_id
                INNER JOIN dbo.Trips tr ON tr.trip_id = b.trip_id
                INNER JOIN dbo.Buses bus ON bus.bus_id = tr.bus_id
                INNER JOIN dbo.Routes r ON r.route_id = tr.route_id
                WHERE p.transaction_reference = @txRef AND b.passenger_id = @passengerId;
                """;
            lookup.Parameters.Add("@txRef", SqlDbType.VarChar, 100).Value = cleanRef;
            lookup.Parameters.Add("@passengerId", SqlDbType.UniqueIdentifier).Value = passengerId;

            await using var reader = await lookup.ExecuteReaderAsync(cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                throw new BookingNotFoundException("Chapa payment reference was not found for your account.");
            }

            bookingId = reader.GetInt64(0);
            tripId = reader.GetInt64(1);
            expectedAmount = reader.GetDecimal(2);
            currentPaymentStatus = reader.GetString(3);
            plateNumber = reader.GetString(4);
            origin = reader.GetString(5);
            destination = reader.GetString(6);
        }

        if (string.Equals(currentPaymentStatus, "Successful", StringComparison.OrdinalIgnoreCase))
        {
            return await BuildBookingReservationSummaryAsync(connection, null, bookingId, tripId, plateNumber, "Paid", cancellationToken);
        }

        var verification = await chapaPaymentService.VerifyPaymentAsync(cleanRef, cancellationToken);
        var normalized = verification.Status.Trim().ToUpperInvariant();

        if (normalized is "FAILED" or "CANCELLED" or "EXPIRED")
        {
            await using var failCmd = connection.CreateCommand();
            failCmd.CommandText = """
                UPDATE dbo.Payments SET payment_status = 'Failed' WHERE transaction_reference = @txRef AND payment_status = 'Pending';
                """;
            failCmd.Parameters.Add("@txRef", SqlDbType.VarChar, 100).Value = cleanRef;
            await failCmd.ExecuteNonQueryAsync(cancellationToken);
            throw new BookingConflictException($"Chapa payment was {verification.Status.ToLowerInvariant()}.");
        }

        if (normalized is not ("SUCCESS" or "SUCCEEDED" or "PAID" or "COMPLETED"))
        {
            throw new BookingConflictException("Chapa payment is still pending. Please finish checkout before verifying.");
        }

        if (verification.AmountEtb + 0.01m < expectedAmount)
        {
            throw new BookingConflictException("Verified Chapa amount does not match the booking total.");
        }

        await using var tx = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        try
        {
            await using var confirmCmd = connection.CreateCommand();
            confirmCmd.Transaction = tx;
            confirmCmd.CommandText = """
                UPDATE dbo.Payments
                SET payment_status = 'Successful', paid_at = SYSUTCDATETIME()
                WHERE transaction_reference = @txRef AND payment_status IN ('Pending', 'Initiated');

                UPDATE dbo.Bookings
                SET booking_status = 'Confirmed', updated_at = SYSUTCDATETIME()
                WHERE booking_id = @bookingId;

                UPDATE dbo.BookingSeats
                SET booking_seat_status = 'Confirmed'
                WHERE booking_id = @bookingId;

                UPDATE ts
                SET ts.seat_status = 'Booked', ts.hold_expires_at = NULL
                FROM dbo.TripSeats ts
                INNER JOIN dbo.BookingSeats bs ON bs.trip_seat_id = ts.trip_seat_id
                WHERE bs.booking_id = @bookingId;

                INSERT INTO dbo.Tickets (booking_seat_id, ticket_number, qr_code_token, ticket_status, issued_at)
                SELECT bs.booking_seat_id,
                       'TKT-' + UPPER(LEFT(REPLACE(CONVERT(varchar(36), NEWID()), '-', ''), 12)),
                       NEWID(),
                       'Issued',
                       SYSUTCDATETIME()
                FROM dbo.BookingSeats bs
                WHERE bs.booking_id = @bookingId
                  AND NOT EXISTS (SELECT 1 FROM dbo.Tickets tk WHERE tk.booking_seat_id = bs.booking_seat_id);
                """;
            confirmCmd.Parameters.Add("@txRef", SqlDbType.VarChar, 100).Value = cleanRef;
            confirmCmd.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;
            await confirmCmd.ExecuteNonQueryAsync(cancellationToken);

            await InsertNotificationAsync(
                connection,
                tx,
                passengerId,
                "Payment Confirmed (Chapa)",
                $"Your Chapa payment of ETB {expectedAmount:F2} ({cleanRef}) for {origin} to {destination} was verified and your ticket(s) were issued.",
                "PaymentConfirmed",
                tripId,
                cancellationToken);

            var summary = await BuildBookingReservationSummaryAsync(connection, tx, bookingId, tripId, plateNumber, "Paid", cancellationToken);
            await tx.CommitAsync(cancellationToken);
            return summary;
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static List<long> ParseBookingIds(IReadOnlyList<string> reservationIds)
    {
        var ids = (reservationIds ?? Array.Empty<string>())
            .Select(r => long.TryParse(r, out var id) ? id : (long?)null)
            .Where(id => id.HasValue)
            .Select(id => id!.Value)
            .Distinct()
            .ToList();

        if (ids.Count == 0)
        {
            throw new ArgumentException("Select valid reservations before paying.");
        }

        return ids;
    }

    private sealed record ChapaPolicySettings(
        bool EnableTelebirr,
        bool EnableCbeBirr,
        bool EnableChapa,
        int TimeoutMinutes,
        string Currency);

    private static (string ProviderName, IReadOnlyList<string>? PreferredSlugs) ResolveChapaPaymentMethod(
        string? requestedMethod,
        ChapaPolicySettings settings)
    {
        var key = (requestedMethod ?? "MOBILE_BANKING").Trim().ToUpperInvariant().Replace(" ", "_");
        return key switch
        {
            "TELEBIRR" => settings.EnableTelebirr
                ? ("Telebirr", (IReadOnlyList<string>?)new[] { "telebirr" })
                : throw new BookingForbiddenException("Telebirr payments are currently disabled in system settings."),
            "CBE_BIRR" or "CBEBIRR" or "CBE" => settings.EnableCbeBirr
                ? ("CBE Birr", (IReadOnlyList<string>?)new[] { "cbebirr" })
                : throw new BookingForbiddenException("CBE Birr payments are currently disabled in system settings."),
            _ => settings.EnableChapa
                ? ("Mobile Banking", (IReadOnlyList<string>?)null)
                : throw new BookingForbiddenException("Chapa mobile banking payments are currently disabled in system settings.")
        };
    }

    private static async Task<ChapaPolicySettings> LoadChapaSettingsAsync(
        SqlConnection connection,
        CancellationToken cancellationToken)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT TOP (1)
                enable_telebirr,
                enable_cbe_birr,
                enable_chapa,
                payment_timeout_minutes,
                currency
            FROM dbo.SystemSettings
            WHERE setting_id = 1;
            """;
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new ChapaPolicySettings(true, true, true, 15, "ETB");
        }
        return new ChapaPolicySettings(
            reader.GetBoolean(0),
            reader.GetBoolean(1),
            reader.GetBoolean(2),
            reader.GetInt32(3),
            reader.GetString(4));
    }

    private static async Task<(string FirstName, string LastName, string Email, string? Phone)> LoadPassengerContactAsync(
        SqlConnection connection,
        Guid passengerId,
        CancellationToken cancellationToken)
    {
        await using var cmd = connection.CreateCommand();
        cmd.CommandText = "SELECT full_name, email, phone_number FROM dbo.Users WHERE user_id = @userId;";
        cmd.Parameters.Add("@userId", SqlDbType.UniqueIdentifier).Value = passengerId;
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new BookingNotFoundException("Passenger account not found.");
        }

        var fullName = reader.GetString(0).Trim();
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var first = parts.Length > 0 ? parts[0] : "Passenger";
        var last = parts.Length > 1 ? string.Join(" ", parts.Skip(1)) : "User";
        var email = reader.GetString(1);
        var phone = reader.IsDBNull(2) ? null : reader.GetString(2);
        return (first, last, email, phone);
    }

    private static async Task<BatchReservationResponse> BuildBookingReservationSummaryAsync(
        SqlConnection connection,
        SqlTransaction? transaction,
        long bookingId,
        long tripId,
        string plateNumber,
        string status,
        CancellationToken cancellationToken)
    {
        var items = new List<ReservationResponse>();
        await using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = """
            SELECT ts.seat_number, bs.seat_price, tk.ticket_number
            FROM dbo.BookingSeats bs
            INNER JOIN dbo.TripSeats ts ON ts.trip_seat_id = bs.trip_seat_id
            LEFT JOIN dbo.Tickets tk ON tk.booking_seat_id = bs.booking_seat_id
            WHERE bs.booking_id = @bookingId;
            """;
        cmd.Parameters.Add("@bookingId", SqlDbType.BigInt).Value = bookingId;

        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new ReservationResponse(
                bookingId.ToString(),
                tripId.ToString(),
                int.Parse(reader.GetString(0)),
                reader.GetDecimal(1),
                status,
                null,
                reader.IsDBNull(2) ? null : reader.GetString(2),
                plateNumber));
        }

        return new BatchReservationResponse(
            tripId.ToString(),
            items,
            items.Sum(r => r.TotalAmount),
            status,
            null,
            plateNumber);
    }
}
