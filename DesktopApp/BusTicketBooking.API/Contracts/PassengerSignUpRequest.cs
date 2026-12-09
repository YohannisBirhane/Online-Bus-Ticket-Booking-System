using System.Text.Json.Serialization;

namespace BusBooking.Api.Contracts;

public sealed record PassengerSignUpRequest(
    [property: JsonPropertyName("full_name")] string? FullName,
    [property: JsonPropertyName("email")] string? Email,
    [property: JsonPropertyName("password")] string? Password,
    [property: JsonPropertyName("phone_number")] string? PhoneNumber);
