using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Auth.Api.DTOs;
using Auth.Api.Entities;
using Microsoft.IdentityModel.Tokens;

namespace Auth.Api.Services;

public interface IJwtTokenService
{
    AuthResponseDto GenerateToken(ApplicationUser user, IList<string> roles);
}

public class JwtTokenService : IJwtTokenService
{
    private readonly IConfiguration _configuration;

    public JwtTokenService(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public AuthResponseDto GenerateToken(ApplicationUser user, IList<string> roles)
    {
        var secretKey = _configuration["Jwt:Key"] 
            ?? throw new InvalidOperationException("Falta configurar 'Jwt:Key' en User Secrets o variables de entorno.");
        var issuer = _configuration["Jwt:Issuer"] ?? "https://auth.comercial.ec";
        var audience = _configuration["Jwt:Audience"] ?? "https://api.comercial.ec";
        var durationMinutes = int.TryParse(_configuration["Jwt:DurationInMinutes"], out var mins) ? mins : 60;

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var userIdStr = user.Id.ToString();
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userIdStr),
            new(ClaimTypes.NameIdentifier, userIdStr),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(ClaimTypes.Name, user.UserName ?? user.Email ?? string.Empty)
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var expires = DateTime.UtcNow.AddMinutes(durationMinutes);

        var tokenDescriptor = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expires,
            signingCredentials: credentials
        );

        var tokenHandler = new JwtSecurityTokenHandler();
        var tokenString = tokenHandler.WriteToken(tokenDescriptor);

        return new AuthResponseDto
        {
            Token = tokenString,
            Expiracion = expires,
            UsuarioId = user.Id,
            Email = user.Email ?? string.Empty,
            Roles = roles
        };
    }
}
