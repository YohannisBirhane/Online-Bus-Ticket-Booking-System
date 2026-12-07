using System.Text.Json.Serialization;

namespace BusBooking.Api.Contracts;

public sealed record SignUpResponse(
    [property: JsonPropertyName("success")] bool Success,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("user_id")] Guid? UserId);
