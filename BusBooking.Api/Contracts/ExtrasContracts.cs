namespace BusBooking.Api.Contracts;

public sealed record NotificationItem(
    long NotificationId,
    string Title,
    string Message,
    string NotificationType,
    bool IsRead,
    DateTime CreatedAt);

public sealed record TripFeedbackSummary(
    long FeedbackId,
    long TripId,
    string PassengerName,
    int Rating,
    string? Comment,
    DateTime CreatedAt);

public sealed record SubmitFeedbackRequest(
    int Rating,
    string? Comment);
