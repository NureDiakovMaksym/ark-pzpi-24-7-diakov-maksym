using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using LeakGuard.Api.Contracts;
using LeakGuard.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace LeakGuard.Api.Services;

public class TokenService(IConfiguration configuration)
{
    public AuthResponse CreateToken(User user)
    {
        var key = configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("JWT key is missing.");

        var expiresAt = DateTime.UtcNow.AddHours(1);

        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.Name),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: "LeakGuard",
            audience: "LeakGuard.Clients",
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        return new AuthResponse(
            user.Id,
            user.Name,
            user.Email,
            user.Role.ToString(),
            new JwtSecurityTokenHandler().WriteToken(token),
            expiresAt);
    }
}
