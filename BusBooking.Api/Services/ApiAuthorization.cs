namespace BusBooking.Api.Services;

public static class ApiAuthorization
{
    public static UserSession? GetSession(HttpContext context, UserSessionStore sessions)
    {
        var authorization = context.Request.Headers.Authorization.ToString();
        if (!authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var token = authorization["Bearer ".Length..].Trim();
        return sessions.TryGet(token, out var session) ? session : null;
    }

    public static bool HasRole(UserSession session, string role) =>
        string.Equals(session.RoleName, role, StringComparison.OrdinalIgnoreCase);
}
