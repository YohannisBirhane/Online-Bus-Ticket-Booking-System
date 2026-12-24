using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace BusTicketBooking.API.Services;

public sealed class ChapaPaymentService(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<ChapaPaymentService> logger) : IChapaPaymentService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<ChapaInitializeResult> InitializeHostedPaymentAsync(
        ChapaInitializeRequest request,
        CancellationToken cancellationToken)
    {
        var (baseUrl, secretKey) = ReadConfig();
        var amountMinorUnits = (long)Math.Round(request.AmountEtb * 100m, MidpointRounding.AwayFromZero);
        if (amountMinorUnits < 100)
        {
            throw new ArgumentException("Chapa payment amount must be at least ETB 1.00.");
        }

        var payload = new
        {
            amount = amountMinorUnits,
            currency = string.IsNullOrWhiteSpace(request.Currency) ? "ETB" : request.Currency.Trim().ToUpperInvariant(),
            merchant_reference = request.MerchantReference,
            preferred_payment_methods = request.PreferredPaymentMethods is { Count: > 0 }
                ? request.PreferredPaymentMethods
                : null,
            customer = new
            {
                first_name = request.FirstName,
                last_name = request.LastName,
                email = request.Email,
                phone_number = request.PhoneNumber
            },
            return_url = request.ReturnUrl,
            customization = new
            {
                title = "Debre Berhan Bus Booking",
                description = $"Bus ticket payment ({request.MerchantReference})"
            }
        };

        var serializerOptions = new JsonSerializerOptions(JsonOptions)
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"{baseUrl}/v2/payments/hosted")
        {
            Content = new StringContent(JsonSerializer.Serialize(payload, serializerOptions), Encoding.UTF8, "application/json")
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secretKey);
        httpRequest.Headers.TryAddWithoutValidation("Idempotency-Key", request.MerchantReference);

        using var response = await httpClient.SendAsync(httpRequest, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Chapa initialize failed ({StatusCode}): {Body}", (int)response.StatusCode, body);
            throw new InvalidOperationException(ExtractMessage(body) ?? "Could not initialize Chapa checkout.");
        }

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        if (!root.TryGetProperty("data", out var data) ||
            !data.TryGetProperty("checkout_url", out var checkoutUrlProp) ||
            string.IsNullOrWhiteSpace(checkoutUrlProp.GetString()))
        {
            throw new InvalidOperationException("Chapa did not return a valid checkout URL.");
        }

        return new ChapaInitializeResult(checkoutUrlProp.GetString()!, request.MerchantReference);
    }

    public async Task<ChapaVerifyResult> VerifyPaymentAsync(
        string merchantReference,
        CancellationToken cancellationToken)
    {
        var (baseUrl, secretKey) = ReadConfig();

        using var httpRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"{baseUrl}/v2/payments/{Uri.EscapeDataString(merchantReference)}/verify");
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secretKey);
        httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        using var response = await httpClient.SendAsync(httpRequest, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Chapa verify failed ({StatusCode}) for {Ref}: {Body}", (int)response.StatusCode, merchantReference, body);
            throw new InvalidOperationException(ExtractMessage(body) ?? "Could not verify Chapa payment.");
        }

        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        if (!root.TryGetProperty("data", out var data))
        {
            throw new InvalidOperationException("Chapa returned an unexpected verification response.");
        }

        var status = data.TryGetProperty("status", out var s) ? s.GetString() ?? "PENDING" : "PENDING";
        var amountMinor = data.TryGetProperty("amount", out var amt) && amt.TryGetInt64(out var minor)
            ? minor
            : 0L;
        var currency = data.TryGetProperty("currency", out var cur) ? cur.GetString() ?? "ETB" : "ETB";
        var chapaRef = data.TryGetProperty("chapa_reference", out var cr) ? cr.GetString() : null;
        var method = data.TryGetProperty("payment_method", out var pm) ? pm.GetString() : null;
        var reason = data.TryGetProperty("reason", out var r) ? r.GetString() : null;

        return new ChapaVerifyResult(
            status,
            amountMinor / 100m,
            currency,
            merchantReference,
            chapaRef,
            method,
            reason);
    }

    private (string BaseUrl, string SecretKey) ReadConfig()
    {
        var section = configuration.GetSection("Chapa");
        var baseUrl = (section["BaseUrl"] ?? "https://api.chapa.global").Trim().TrimEnd('/');
        var secretKey = section["SecretKey"]?.Trim();

        if (string.IsNullOrWhiteSpace(secretKey))
        {
            throw new InvalidOperationException(
                "Chapa secret key is not configured. Set Chapa:SecretKey in user-secrets.");
        }

        return (baseUrl, secretKey);
    }

    private static string? ExtractMessage(string body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("message", out var msg))
            {
                return msg.GetString();
            }
        }
        catch (JsonException)
        {
            // Ignore non-JSON error bodies.
        }

        return null;
    }
}
