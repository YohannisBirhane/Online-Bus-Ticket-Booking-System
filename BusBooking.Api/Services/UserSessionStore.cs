using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace BusBooking.Api.Services;

public sealed record UserSession(
    Guid UserId,
    string Email,
    string FullName,
    string PhoneNumber,
    string RoleName,
    string AccessToken,
    DateTimeOffset ExpiresAt);

public sealed class UserSessionStore
{
    private readonly ConcurrentDictionary<string, UserSession> _sessions = new();

    public UserSession Create(
        Guid userId,
        string email,
        string fullName,
        string phoneNumber,
        string roleName)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        var session = new UserSession(
            userId,
            email,
            fullName,
            phoneNumber,
            roleName,
            token,
            DateTimeOffset.UtcNow.AddHours(12));
        _sessions[token] = session;
        return session;
    }

    public bool TryGet(string token, out UserSession? session)
    {
        if (_sessions.TryGetValue(token, out var current) &&
            current.ExpiresAt > DateTimeOffset.UtcNow)
        {
            session = current;
            return true;
        }

        _sessions.TryRemove(token, out _);
        session = null;
        return false;
    }
}
