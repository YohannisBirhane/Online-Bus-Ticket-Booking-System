using System.Globalization;
using BusTicketBooking.API.DTOs;
using SchemaRoute = BusTicket.Data.Entities.ScriptSchema.Route;

namespace BusTicketBooking.API.Services;

public sealed partial class DesktopDataService
{
    private static bool TryNormalizeBusStatus(string status, out string normalized)
    {
        normalized = status.Trim().ToLowerInvariant() switch
        {
            "active" or "available" => "Available",
            "inactive" => "Inactive",
            "maintenance" => "Maintenance",
            _ => string.Empty
        };
        return normalized.Length > 0;
    }

    private static bool TryNormalizeTripStatus(string status, out string normalized)
    {
        normalized = status.Trim().ToLowerInvariant() switch
        {
            "on route" or "departed" or "started" => "Started",
            "scheduled" => "Scheduled",
            "boarding" => "Boarding",
            "delayed" => "Delayed",
            "completed" => "Completed",
            "cancelled" => "Cancelled",
            "archived" => "Archived",
            _ => string.Empty
        };
        return normalized.Length > 0;
    }

    private static bool TryNormalizeBookingStatus(string status, out string normalized)
    {
        normalized = status.Trim().ToLowerInvariant() switch
        {
            "pending" or "awaitingpayment" => "Pending",
            "confirmed" => "Confirmed",
            _ => string.Empty
        };
        return normalized.Length > 0;
    }

    private static bool TryNormalizeTicketStatus(string status, out string normalized)
    {
        normalized = status.Trim().ToLowerInvariant() switch
        {
            "valid" or "issued" => "Issued",
            "boarded" or "used" => "Used",
            "scanned" => "Scanned",
            "cancelled" => "Cancelled",
            "expired" => "Expired",
            _ => string.Empty
        };
        return normalized.Length > 0;
    }

    private static bool TryNormalizePaymentStatus(string status, out string normalized)
    {
        normalized = status.Trim().ToLowerInvariant() switch
        {
            "paid" or "successful" => "Successful",
            "pending" or "initiated" => "Pending",
            "failed" => "Failed",
            "cancelled" => "Cancelled",
            "refunded" => "Refunded",
            _ => string.Empty
        };
        return normalized.Length > 0;
    }

    private static int? ParseDurationMinutes(string? duration)
    {
        if (string.IsNullOrWhiteSpace(duration)) return null;
        if (int.TryParse(duration, out var minutes)) return minutes > 0 ? minutes : null;
        if (TimeSpan.TryParse(duration, CultureInfo.CurrentCulture, out var span))
            return span.TotalMinutes > 0 ? (int)span.TotalMinutes : null;
        return null;
    }

    private static bool TryParseTripTimes(
        TripRecordDto dto,
        SchemaRoute route,
        out DateTime departure,
        out DateTime arrival,
        out string? error)
    {
        error = null;
        var date = dto.DepartureDate.Date;
        if (!DateTime.TryParse($"{date:yyyy-MM-dd} {dto.DepartureTime}", CultureInfo.CurrentCulture, DateTimeStyles.None, out departure))
        {
            arrival = default;
            error = "Enter a valid departure date and time.";
            return false;
        }
        if (!string.IsNullOrWhiteSpace(dto.EstimatedArrival))
        {
            if (!DateTime.TryParse($"{date:yyyy-MM-dd} {dto.EstimatedArrival}", CultureInfo.CurrentCulture, DateTimeStyles.None, out arrival))
            {
                error = "Enter a valid expected arrival time.";
                return false;
            }
            if (arrival <= departure) arrival = arrival.AddDays(1);
        }
        else if (route.EstimatedDurationMinutes is > 0)
        {
            arrival = departure.AddMinutes(route.EstimatedDurationMinutes.Value);
        }
        else
        {
            arrival = default;
            error = "Enter an expected arrival time or configure a route duration.";
            return false;
        }
        if (arrival <= departure)
        {
            error = "Expected arrival must be later than departure.";
            return false;
        }
        return true;
    }

    private static string CreateReference(string prefix) =>
        $"{prefix}-{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 13, prefix.Length + 33)].ToUpperInvariant();

    private static string? EmptyToNull(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static ServiceResult<T> Success<T>(T? value, int statusCode, string message) =>
        new(true, statusCode, message, value);

    private static ServiceResult<T> Failure<T>(int statusCode, string message) =>
        new(false, statusCode, message);
}
