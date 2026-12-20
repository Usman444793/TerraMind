using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TerraMind.Server.Infrastructure.Persistence;
namespace TerraMind.Server.Controllers;
[ApiController]
[Authorize]
[Route("api/v1/security")]
public sealed class SecurityAuditController(TerraMindDbContext db) : ControllerBase
{
    [HttpGet("posture")]
    public async Task<IActionResult> GetSecurityPosture(CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var recentLogs = await db.AuditLogs.AsNoTracking()
            .Where(l => l.UserId == userId)
            .OrderByDescending(l => l.CreatedAtUtc)
            .Take(25)
            .Select(l => new
            {
                l.Id,
                l.EventType,
                l.Severity,
                l.IpAddress,
                l.ResourcePath,
                l.StatusCode,
                l.Details,
                l.CreatedAtUtc
            })
            .ToListAsync(ct);
        var activeSessions = await db.RefreshTokens
            .CountAsync(rt => rt.UserId == userId && rt.RevokedAtUtc == null && rt.ExpiresAtUtc > DateTime.UtcNow, ct);
        return Ok(new
        {
            controls = new[]
            {
                new { name = "Encryption at Rest", status = "Active", detail = "AES-256-GCM authenticated encryption (96-bit CSPRNG nonce + 128-bit tag) on PII, field notes, plots & AI advisories." },
                new { name = "Encryption in Transit", status = "Active", detail = "HTTPS Redirection + HSTS (max-age=31536000; includeSubDomains; preload)." },
                new { name = "Password & Session Security", status = "Active", detail = "PBKDF2-HMAC-SHA512 (310,000 iterations), HS512 JWT (15 min), Rotating HttpOnly Refresh Tokens with Reuse Attack Family Revocation." },
                new { name = "External OAuth 2.0", status = "Active", detail = "Google OAuth 2.0 & Meta (Facebook) OAuth 2.0 identity federation." },
                new { name = "XSS & SQL Injection Defense", status = "Active", detail = "Strict CSP, X-Frame-Options DENY, Server-Side InputSanitizer, WAF Query Inspection, 100% Parameterized EF Core LINQ." },
                new { name = "DoS / Rate Limiting", status = "Active", detail = "Partitioned Fixed/Sliding-Window Rate Limiters (Auth: 15/min, AI: 30/min, Global: 180/min), Request Size Caps & Account Lockout." },
                new { name = "RFC 6238 TOTP 2FA", status = "Active", detail = "100% free Google/Microsoft Authenticator 6-digit TOTP with AES-256-GCM encrypted secrets." },
                new { name = "Observability & Drift", status = "Active", detail = "Correlation-ID distributed tracing, Prometheus /metrics exporter, and PSI ML data drift alerts." },
                new { name = "PostgreSQL pgvector", status = "Active", detail = "128-dimensional unit-normalized agronomic embeddings with HNSW vector_cosine_ops indexing." }
            },
            activeSessions,
            recentAuditLogs = recentLogs
        });
    }
}