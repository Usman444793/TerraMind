using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using TerraMind.Server.Domain.Entities;
namespace TerraMind.Server.Infrastructure.Security;
public sealed record TokenPairResult(
    string AccessToken,
    DateTime AccessTokenExpiresUtc,
    string RawRefreshToken,
    string RefreshTokenHash,
    DateTime RefreshTokenExpiresUtc);
public interface IJwtTokenService
{
    TokenPairResult GenerateTokenPair(ApplicationUser user);
    string HashRefreshToken(string rawRefreshToken);
    ClaimsPrincipal? ValidateAccessToken(string token);
}
public sealed class JwtTokenService : IJwtTokenService
{
    private readonly string _issuer;
    private readonly string _audience;
    private readonly SymmetricSecurityKey _signingKey;
    private readonly int _accessTokenMinutes;
    private readonly int _refreshTokenDays;

    public JwtTokenService(IConfiguration configuration)
    {
        _issuer = configuration["Jwt:Issuer"] ?? "https://terramind.enterprise";
        _audience = configuration["Jwt:Audience"] ?? "https://terramind.enterprise/api";
        var secret = configuration["Jwt:SigningKey"]
            ?? Environment.GetEnvironmentVariable("TERRAMIND_JWT_SECRET")
            ?? "TerraMind-Enterprise-Super-Secret-HMAC-SHA512-Signing-Key-Min-64-Chars-2026!!";

        // Ensure at least 64 bytes for HS512 strength
        var keyBytes = secret.Length >= 64
            ? Encoding.UTF8.GetBytes(secret)
            : SHA512.HashData(Encoding.UTF8.GetBytes(secret));

        _signingKey = new SymmetricSecurityKey(keyBytes);
        _accessTokenMinutes = int.TryParse(configuration["Jwt:AccessTokenMinutes"], out var mins) ? mins : 15;
        _refreshTokenDays = int.TryParse(configuration["Jwt:RefreshTokenDays"], out var days) ? days : 14;
    }
    public TokenPairResult GenerateTokenPair(ApplicationUser user)
    {
        var now = DateTime.UtcNow;
        var accessExpires = now.AddMinutes(_accessTokenMinutes);
        var refreshExpires = now.AddDays(_refreshTokenDays);
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(JwtRegisteredClaimNames.Name, user.FullName),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString("N")),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role),
            new("auth_provider", user.AuthProvider)
        };

        var credentials = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha512);
        var tokenDescriptor = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            notBefore: now,
            expires: accessExpires,
            signingCredentials: credentials);
        var accessToken = new JwtSecurityTokenHandler().WriteToken(tokenDescriptor);
        var rawRefreshBytes = RandomNumberGenerator.GetBytes(64);
        var rawRefreshToken = Convert.ToBase64String(rawRefreshBytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');

        var refreshHash = HashRefreshToken(rawRefreshToken);

        return new TokenPairResult(accessToken, accessExpires, rawRefreshToken, refreshHash, refreshExpires);
    }

    public string HashRefreshToken(string rawRefreshToken)
    {
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawRefreshToken));
        return Convert.ToHexString(hashBytes);
    }

    public ClaimsPrincipal? ValidateAccessToken(string token)
    {
        var handler = new JwtSecurityTokenHandler();
        try
        {
            return handler.ValidateToken(token, new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidIssuer = _issuer,
                ValidateAudience = true,
                ValidAudience = _audience,
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = _signingKey,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,
                ValidAlgorithms = [SecurityAlgorithms.HmacSha512]
            }, out _);
        }
        catch
        {
            return null;
        }
    }
}
