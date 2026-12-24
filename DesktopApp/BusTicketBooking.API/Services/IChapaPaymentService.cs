namespace BusTicketBooking.API.Services;

public sealed record ChapaInitializeRequest(
    decimal AmountEtb,
    string Currency,
    string MerchantReference,
    string FirstName,
    string LastName,
    string Email,
    string? PhoneNumber,
    string ReturnUrl,
    IReadOnlyList<string>? PreferredPaymentMethods = null);

public sealed record ChapaInitializeResult(
    string CheckoutUrl,
    string MerchantReference);

public sealed record ChapaVerifyResult(
    string Status,
    decimal AmountEtb,
    string Currency,
    string MerchantReference,
    string? ChapaReference,
    string? PaymentMethod,
    string? Reason);

public interface IChapaPaymentService
{
    Task<ChapaInitializeResult> InitializeHostedPaymentAsync(
        ChapaInitializeRequest request,
        CancellationToken cancellationToken);

    Task<ChapaVerifyResult> VerifyPaymentAsync(
        string merchantReference,
        CancellationToken cancellationToken);
}
