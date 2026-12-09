using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BusTicket.Data.Entities;
using Microsoft.IdentityModel.Tokens;

namespace BusTicketBooking.API.Services;

public interface IJwtTokenService
{
    string GenerateToken(User user);
}

public class JwtTokenService(IConfiguration configuration) : IJwtTokenService
{
    public string GenerateToken(User user)
    {
        var jwtSection = configuration.GetSection("Jwt");
        var key = jwtSection["Key"]
            ?? throw new InvalidOperationException("Jwt:Key configuration is missing.");
        var issuer = jwtSection["Issuer"] ?? "BusTicketBooking.API";
        var audience = jwtSection["Audience"] ?? "BusTicketBooking.Clients";
        int expirationMinutes = int.TryParse(jwtSection["ExpirationMinutes"], out int mins) ? mins : 120;

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserCode),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role),
            new("username", user.Username),
            new("dbId", user.Id.ToString())
        };

        var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(expirationMinutes),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
