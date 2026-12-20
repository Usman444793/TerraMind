using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Facebook;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TerraMind.Server.Application.DTOs;
using TerraMind.Server.Domain.Entities;
using TerraMind.Server.Infrastructure.Persistence;
using TerraMind.Server.Infrastructure.Security;
namespace TerraMind.Server.Controllers;
[ApiController]
[Route("api/v1/auth")]
public sealed partial class AuthController(
    TerraMindDbContext db,
    IPasswordHashingService passwordHasher,
    IJwtTokenService jwtService,
    ITotpTwoFactorService totpService,
    IConfiguration configuration) : ControllerBase
{
    private const string RefreshCookieName = "tm_refresh_token";
    private const int MaxFailedAttempts = 5;
    [GeneratedRegex(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z\d]).{10,}$")]
    private static partial Regex StrongPasswordRegex();
    [HttpGet("providers")]
    [AllowAnonymous]
    public IActionResult GetExternalProviders()
    {
        var googleConfigured = !string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientId"])
            && !string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientSecret"]);
        var metaConfigured = !string.IsNullOrWhiteSpace(configuration["Authentication:Facebook:AppId"])
            && !string.IsNullOrWhiteSpace(configuration["Authentication:Facebook:AppSecret"]);
        var microsoftConfigured = !string.IsNullOrWhiteSpace(configuration["Authentication:Microsoft:ClientId"])
            && !string.IsNullOrWhiteSpace(configuration["Authentication:Microsoft:ClientSecret"]);
        return Ok(new
        {
            google = new { enabled = googleConfigured, endpoint = "/api/v1/auth/external/google" },
            meta = new { enabled = metaConfigured, endpoint = "/api/v1/auth/external/meta" },
            microsoft = new { enabled = microsoftConfigured, endpoint = "/api/v1/auth/external/microsoft" }
        });
    }
    [HttpPost("register")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<AuthResponse>> Register([FromBody] RegisterRequest request, CancellationToken ct)
    {
        if (!StrongPasswordRegex().IsMatch(request.Password))
        {
            return BadRequest(new
            {
                error = "WeakPassword",
                message = "Password must be at least 10 characters and include uppercase, lowercase, number, and special character."
            });
        }
        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalizedEmail, ct))
        {
            return Conflict(new { error = "EmailExists", message = "An account with this email already exists." });
        }
        var user = new ApplicationUser
        {
            FullName = InputSanitizer.SanitizePlainText(request.FullName, 120),
            Email = request.Email.Trim().ToLowerInvariant(),
            NormalizedEmail = normalizedEmail,
            PasswordHash = passwordHasher.HashPassword(request.Password),
            Role = "Agronomist",
            Organization = InputSanitizer.SanitizePlainText(request.Organization, 160),
            EncryptedContactPhone = string.IsNullOrWhiteSpace(request.ContactPhone)
                ? null
                : InputSanitizer.SanitizePlainText(request.ContactPhone, 40),
            AuthProvider = "Local",
            LastLoginAtUtc = DateTime.UtcNow
        };
        db.Users.Add(user);
        var tokens = await IssueAndPersistTokensAsync(user, null, ct);
        await RecordAuditAsync(user.Id, "USER_REGISTERED", "Info", 201, $"Registered local account ({user.Email})", ct);
        return CreatedAtAction(nameof(Me), ToAuthResponse(user, tokens));
    }
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<AuthResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
    {
        var normalizedEmail = request.Email.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, ct);
        if (user is null || string.IsNullOrEmpty(user.PasswordHash))
        {
            await RecordAuditAsync(null, "LOGIN_FAILED", "Warning", 401, $"Invalid login attempt for {normalizedEmail}", ct);
            return Unauthorized(new { error = "InvalidCredentials", message = "Invalid email or password." });
        }
        if (user.LockoutEndUtc.HasValue && user.LockoutEndUtc.Value > DateTime.UtcNow)
        {
            var remaining = (int)Math.Ceiling((user.LockoutEndUtc.Value - DateTime.UtcNow).TotalMinutes);
            await RecordAuditAsync(user.Id, "LOGIN_LOCKED_OUT", "Warning", 423, "Account locked due to repeated failed attempts", ct);
            return StatusCode(StatusCodes.Status423Locked, new
            {
                error = "AccountLocked",
                message = $"Account temporarily locked. Retry in {remaining} minute(s)."
            });
        }
        if (!passwordHasher.VerifyPassword(request.Password, user.PasswordHash))
        {
            user.FailedLoginAttempts++;
            if (user.FailedLoginAttempts >= MaxFailedAttempts)
            {
                user.LockoutEndUtc = DateTime.UtcNow.AddMinutes(15);
                user.FailedLoginAttempts = 0;
            }
            await db.SaveChangesAsync(ct);
            await RecordAuditAsync(user.Id, "LOGIN_FAILED", "Warning", 401, "Incorrect password", ct);
            return Unauthorized(new { error = "InvalidCredentials", message = "Invalid email or password." });
        }
        if (user.TwoFactorEnabled && !string.IsNullOrWhiteSpace(user.EncryptedTotpSecret))
        {
            if (string.IsNullOrWhiteSpace(request.TotpCode))
            {
                return StatusCode(StatusCodes.Status403Forbidden, new
                {
                    error = "TwoFactorRequired",
                    message = "Enter the 6-digit code from your Authenticator app or a 1-time MFA recovery backup code."
                });
            }
            var validTotp = totpService.VerifyCode(user.EncryptedTotpSecret, request.TotpCode);
            var usedRecovery = !validTotp && TryConsumeRecoveryCode(user, request.TotpCode);
            if (!validTotp && !usedRecovery)
            {
                await RecordAuditAsync(user.Id, "LOGIN_2FA_FAILED", "Warning", 401, "Invalid TOTP 2FA or recovery code", ct);
                return Unauthorized(new
                {
                    error = "InvalidTotpCode",
                    message = "Invalid 6-digit 2FA or recovery code. Check your device clock (NTP auto-sync) or use a 1-time recovery backup code.",
                    serverUtc = DateTimeOffset.UtcNow.ToString("O")
                });
            }
            if (usedRecovery)
            {
                await RecordAuditAsync(user.Id, "LOGIN_2FA_RECOVERY_USED", "Warning", 200, "Logged in using a 1-time MFA recovery backup code.", ct);
            }
        }
        user.FailedLoginAttempts = 0;
        user.LockoutEndUtc = null;
        user.LastLoginAtUtc = DateTime.UtcNow;
        var tokens = await IssueAndPersistTokensAsync(user, null, ct);
        await RecordAuditAsync(user.Id, "LOGIN_SUCCESS", "Info", 200, "Authenticated via Local JWT", ct);
        return Ok(ToAuthResponse(user, tokens));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<ActionResult<AuthResponse>> Refresh([FromBody] RefreshRequest? request, CancellationToken ct)
    {
        var rawToken = request?.RefreshToken;
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            Request.Cookies.TryGetValue(RefreshCookieName, out rawToken);
        }
        if (string.IsNullOrWhiteSpace(rawToken))
            return Unauthorized(new { error = "MissingRefreshToken", message = "Refresh token is required." });
        var hash = jwtService.HashRefreshToken(rawToken);
        var existing = await db.RefreshTokens.Include(rt => rt.User).FirstOrDefaultAsync(rt => rt.TokenHash == hash, ct);
        if (existing is null)
            return Unauthorized(new { error = "InvalidRefreshToken", message = "Refresh token not recognized." });
        if (existing.RevokedAtUtc is not null)
        {
            var familyTokens = await db.RefreshTokens.Where(rt => rt.TokenFamilyId == existing.TokenFamilyId && rt.RevokedAtUtc == null).ToListAsync(ct);
            foreach (var ft in familyTokens)
            {
                ft.RevokedAtUtc = DateTime.UtcNow;
                ft.RevocationReason = "RefreshTokenReuseDetected";
            }
            await db.SaveChangesAsync(ct);
            await RecordAuditAsync(existing.UserId, "REFRESH_TOKEN_REUSE_ATTACK", "Critical", 401,
                $"Revoked token family {existing.TokenFamilyId} after replay attempt.", ct);
            return Unauthorized(new
            {
                error = "TokenReuseDetected",
                message = "Security alert: refresh token reuse detected. All sessions in this family were revoked."
            });
        }
        if (existing.ExpiresAtUtc <= DateTime.UtcNow)
            return Unauthorized(new { error = "RefreshTokenExpired", message = "Session expired. Please sign in again." });
        var newPair = jwtService.GenerateTokenPair(existing.User);
        existing.RevokedAtUtc = DateTime.UtcNow;
        existing.ReplacedByTokenHash = newPair.RefreshTokenHash;
        existing.RevocationReason = "Rotated";
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = existing.UserId,
            TokenHash = newPair.RefreshTokenHash,
            TokenFamilyId = existing.TokenFamilyId,
            ExpiresAtUtc = newPair.RefreshTokenExpiresUtc,
            CreatedByIp = GetClientIp()
        });
        await db.SaveChangesAsync(ct);
        SetRefreshCookie(newPair.RawRefreshToken, newPair.RefreshTokenExpiresUtc);
        return Ok(ToAuthResponse(existing.User, newPair));
    }
    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout([FromBody] RefreshRequest? request, CancellationToken ct)
    {
        var rawToken = request?.RefreshToken;
        if (string.IsNullOrWhiteSpace(rawToken))
            Request.Cookies.TryGetValue(RefreshCookieName, out rawToken);
        if (!string.IsNullOrWhiteSpace(rawToken))
        {
            var hash = jwtService.HashRefreshToken(rawToken);
            var token = await db.RefreshTokens.FirstOrDefaultAsync(rt => rt.TokenHash == hash, ct);
            if (token is not null && token.RevokedAtUtc is null)
            {
                token.RevokedAtUtc = DateTime.UtcNow;
                token.RevocationReason = "UserLogout";
                await db.SaveChangesAsync(ct);
            }
        }
        Response.Cookies.Delete(RefreshCookieName);
        var userId = GetCurrentUserId();
        await RecordAuditAsync(userId, "USER_LOGOUT", "Info", 200, "Session terminated and refresh token revoked.", ct);
        return Ok(new { message = "Logged out securely." });
    }
    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserProfileDto>> Me(CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null)
            return Unauthorized();
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId.Value, ct);
        if (user is null)
            return NotFound();

        return Ok(ToProfile(user));
    }
    [HttpPost("2fa/setup")]
    [Authorize]
    public async Task<IActionResult> SetupTwoFactor([FromQuery] bool regenerate = false, CancellationToken ct = default)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId.Value, ct);
        if (user is null) return NotFound();

        // Reuse an existing pending secret unless explicitly regenerating or already enabled,
        // preventing accidental double-clicks from invalidating a QR code the user just scanned.
        string secret;
        if (!regenerate && !user.TwoFactorEnabled && !string.IsNullOrWhiteSpace(user.EncryptedTotpSecret))
        {
            secret = user.EncryptedTotpSecret;
        }
        else
        {
            secret = totpService.GenerateBase32Secret();
            user.EncryptedTotpSecret = secret;
            await db.SaveChangesAsync(ct);
        }

        var otpAuthUri = totpService.BuildOtpAuthUri(user.Email, secret);
        return Ok(new
        {
            secret,
            otpAuthUri,
            issuer = "TerraMind",
            accountEmail = user.Email,
            digits = 6,
            periodSeconds = 30,
            serverUtc = DateTimeOffset.UtcNow.ToString("O"),
            twoFactorEnabled = user.TwoFactorEnabled
        });
    }
    [HttpPost("2fa/enable")]
    [Authorize]
    public async Task<IActionResult> EnableTwoFactor([FromBody] TotpCodeRequest req, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId.Value, ct);
        if (user is null || string.IsNullOrWhiteSpace(user.EncryptedTotpSecret))
            return BadRequest(new { error = "TwoFactorNotInitialized", message = "Scan the QR code first by clicking Setup Authenticator 2FA." });
        if (!totpService.VerifyCode(user.EncryptedTotpSecret, req.Code))
            return BadRequest(new
            {
                error = "InvalidTotpCode",
                message = "Verification code did not match. Ensure your PC and phone clocks are synced to automatic network time, then enter the fresh 6-digit code.",
                serverUtc = DateTimeOffset.UtcNow.ToString("O")
            });
        user.TwoFactorEnabled = true;
        var recoveryCodes = GenerateAndStoreRecoveryCodes(user);
        await db.SaveChangesAsync(ct);
        await RecordAuditAsync(user.Id, "TWO_FACTOR_ENABLED", "Info", 200, "RFC 6238 TOTP 2FA activated via QR Authenticator with 8 recovery backup codes.", ct);
        return Ok(new
        {
            twoFactorEnabled = true,
            recoveryCodes,
            user = ToProfile(user),
            message = "Two-Factor Authentication (QR Authenticator) is now active. Save your 8 one-time recovery codes safely!"
        });
    }
    [HttpPost("2fa/recovery-codes")]
    [Authorize]
    public async Task<IActionResult> RegenerateRecoveryCodes(CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId.Value, ct);
        if (user is null || !user.TwoFactorEnabled)
            return BadRequest(new { error = "TwoFactorNotEnabled", message = "Enable 2FA first to generate recovery backup codes." });
        var recoveryCodes = GenerateAndStoreRecoveryCodes(user);
        await db.SaveChangesAsync(ct);
        await RecordAuditAsync(user.Id, "MFA_RECOVERY_CODES_REGENERATED", "Info", 200, "Generated 8 fresh one-time MFA recovery backup codes.", ct);
        return Ok(new { recoveryCodes, message = "8 fresh one-time recovery codes generated. Previous codes are invalidated." });
    }
    [HttpPost("2fa/disable")]
    [Authorize]
    public async Task<IActionResult> DisableTwoFactor([FromBody] TotpCodeRequest req, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (userId is null) return Unauthorized();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId.Value, ct);
        if (user is null || string.IsNullOrWhiteSpace(user.EncryptedTotpSecret))
            return BadRequest(new { error = "TwoFactorNotEnabled", message = "2FA is not currently enabled." });
        var validTotp = totpService.VerifyCode(user.EncryptedTotpSecret, req.Code);
        var usedRecovery = !validTotp && TryConsumeRecoveryCode(user, req.Code);
        if (!validTotp && !usedRecovery)
            return BadRequest(new
            {
                error = "InvalidTotpCode",
                message = "Invalid 6-digit TOTP or recovery code. Check your Authenticator app and device clock.",
                serverUtc = DateTimeOffset.UtcNow.ToString("O")
            });
        user.TwoFactorEnabled = false;
        user.EncryptedTotpSecret = null;
        user.EncryptedMfaRecoveryCodesJson = null;
        await db.SaveChangesAsync(ct);
        await RecordAuditAsync(user.Id, "TWO_FACTOR_DISABLED", "Warning", 200, "RFC 6238 TOTP 2FA disabled.", ct);
        return Ok(new { twoFactorEnabled = false, user = ToProfile(user), message = "Two-Factor Authentication disabled." });
    }
    [HttpPost("password-reset/request")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<IActionResult> RequestPasswordReset([FromBody] PasswordResetRequestDto req, CancellationToken ct)
    {
        var normalizedEmail = req.Email.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, ct);
        if (user is null)
        {
            return Ok(new { message = "If an account exists for that email, a reset token has been issued." });
        }
        var rawToken = "TMR-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        user.PasswordResetTokenHash = HashSha256(rawToken);
        user.PasswordResetExpiresUtc = DateTime.UtcNow.AddMinutes(15);
        await db.SaveChangesAsync(ct);
        await RecordAuditAsync(user.Id, "PASSWORD_RESET_REQUESTED", "Warning", 200, "15-minute password reset token issued.", ct);
        var exposeDevToken = string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Development", StringComparison.OrdinalIgnoreCase)
            || string.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "Testing", StringComparison.OrdinalIgnoreCase);
        return Ok(new
        {
            message = "Password reset token issued (valid for 15 minutes).",
            expiresMinutes = 15,
            devResetToken = exposeDevToken ? rawToken : null
        });
    }
    [HttpPost("password-reset/confirm")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public async Task<IActionResult> ConfirmPasswordReset([FromBody] PasswordResetConfirmDto req, CancellationToken ct)
    {
        if (!StrongPasswordRegex().IsMatch(req.NewPassword))
            return BadRequest(new { error = "WeakPassword", message = "Password must be at least 10 characters with uppercase, lowercase, number, and special character." });
        var normalizedEmail = req.Email.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, ct);
        if (user is null
            || string.IsNullOrWhiteSpace(user.PasswordResetTokenHash)
            || !user.PasswordResetExpiresUtc.HasValue
            || user.PasswordResetExpiresUtc.Value < DateTime.UtcNow)
        {
            return BadRequest(new { error = "InvalidOrExpiredToken", message = "Password reset token is invalid or expired." });
        }
        var providedHash = HashSha256(req.ResetToken.Trim());
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(providedHash), Encoding.UTF8.GetBytes(user.PasswordResetTokenHash)))
            return BadRequest(new { error = "InvalidOrExpiredToken", message = "Password reset token is invalid or expired." });

        user.PasswordHash = passwordHasher.HashPassword(req.NewPassword);
        user.PasswordResetTokenHash = null;
        user.PasswordResetExpiresUtc = null;
        user.FailedLoginAttempts = 0;
        user.LockoutEndUtc = null;
        var activeTokens = await db.RefreshTokens.Where(rt => rt.UserId == user.Id && rt.RevokedAtUtc == null).ToListAsync(ct);
        foreach (var rt in activeTokens)
        {
            rt.RevokedAtUtc = DateTime.UtcNow;
            rt.RevocationReason = "PasswordReset";
        }
        await db.SaveChangesAsync(ct);
        await RecordAuditAsync(user.Id, "PASSWORD_RESET_COMPLETED", "Info", 200, "Password updated and all prior sessions revoked.", ct);
        return Ok(new { message = "Password reset successfully. Sign in with your new password." });
    }
    [HttpGet("external/{provider}")]
    [AllowAnonymous]
    [EnableRateLimiting("auth-strict")]
    public IActionResult ExternalLogin(string provider, [FromQuery] string? returnUrl = null)
    {
        var normalizedProvider = provider.Trim().ToLowerInvariant();
        string scheme;
        bool isConfigured;
        if (normalizedProvider == "google")
        {
            scheme = GoogleDefaults.AuthenticationScheme;
            isConfigured = !string.IsNullOrWhiteSpace(configuration["Authentication:Google:ClientId"]);
        }
        else if (normalizedProvider is "meta" or "facebook")
        {
            scheme = FacebookDefaults.AuthenticationScheme;
            isConfigured = !string.IsNullOrWhiteSpace(configuration["Authentication:Facebook:AppId"]);
        }
        else if (normalizedProvider is "microsoft" or "ms")
        {
            scheme = "Microsoft";
            isConfigured = !string.IsNullOrWhiteSpace(configuration["Authentication:Microsoft:ClientId"])
                && !string.IsNullOrWhiteSpace(configuration["Authentication:Microsoft:ClientSecret"]);
        }
        else
        {
            return BadRequest(new { error = "UnsupportedProvider", message = "Supported providers: google, meta, microsoft." });
        }
        if (!isConfigured)
        {
            var cfgHint = normalizedProvider == "google"
                ? "Google:ClientId/ClientSecret"
                : normalizedProvider is "microsoft" or "ms"
                    ? "Microsoft:ClientId/ClientSecret"
                    : "Facebook:AppId/AppSecret";
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                error = "OAuthNotConfigured",
                provider = normalizedProvider,
                message = $"Configure Authentication:{cfgHint} in appsettings or environment variables to enable live {provider.ToUpperInvariant()} OAuth."
            });
        }
        var safeReturn = string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith('/')
            ? "/dashboard"
            : returnUrl;
        var props = new AuthenticationProperties
        {
            RedirectUri = Url.Action(nameof(ExternalCallback), new { provider = normalizedProvider, returnUrl = safeReturn })
        };
        return Challenge(props, scheme);
    }
    [HttpGet("external/callback")]
    [AllowAnonymous]
    public async Task<IActionResult> ExternalCallback([FromQuery] string provider, [FromQuery] string? returnUrl = "/dashboard", CancellationToken ct = default)
    {
        var authResult = await HttpContext.AuthenticateAsync("ExternalCookie");
        if (!authResult.Succeeded || authResult.Principal is null)
        {
            return Redirect("/login?oauthError=authentication_failed");
        }
        var email = authResult.Principal.FindFirstValue(ClaimTypes.Email);
        var subject = authResult.Principal.FindFirstValue(ClaimTypes.NameIdentifier);
        var name = authResult.Principal.FindFirstValue(ClaimTypes.Name) ?? email ?? "TerraMind User";
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(subject))
        {
            await HttpContext.SignOutAsync("ExternalCookie");
            return Redirect("/login?oauthError=missing_email_claim");
        }
        var normalizedEmail = email.Trim().ToUpperInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalizedEmail, ct);
        var isGoogle = provider.Equals("google", StringComparison.OrdinalIgnoreCase);
        var isMicrosoft = provider.Equals("microsoft", StringComparison.OrdinalIgnoreCase) || provider.Equals("ms", StringComparison.OrdinalIgnoreCase);
        if (user is null)
        {
            user = new ApplicationUser
            {
                FullName = InputSanitizer.SanitizePlainText(name, 120),
                Email = email.Trim().ToLowerInvariant(),
                NormalizedEmail = normalizedEmail,
                Role = "Agronomist",
                AuthProvider = isGoogle ? "Google" : isMicrosoft ? "Microsoft" : "Meta",
                GoogleSubjectId = isGoogle ? subject : null,
                MicrosoftSubjectId = isMicrosoft ? subject : null,
                MetaSubjectId = (!isGoogle && !isMicrosoft) ? subject : null,
                LastLoginAtUtc = DateTime.UtcNow
            };
            db.Users.Add(user);
        }
        else
        {
            if (isGoogle)
                user.GoogleSubjectId ??= subject;
            else if (isMicrosoft)
                user.MicrosoftSubjectId ??= subject;
            else
                user.MetaSubjectId ??= subject;
            user.LastLoginAtUtc = DateTime.UtcNow;
        }
        var tokens = await IssueAndPersistTokensAsync(user, null, ct);
        await HttpContext.SignOutAsync("ExternalCookie");
        await RecordAuditAsync(user.Id, $"OAUTH_LOGIN_{provider.ToUpperInvariant()}", "Info", 200, "External OAuth login succeeded", ct);
        var safeReturn = string.IsNullOrWhiteSpace(returnUrl) || !returnUrl.StartsWith('/') ? "/dashboard" : returnUrl;        
        return Redirect($"/auth/callback#access_token={Uri.EscapeDataString(tokens.AccessToken)}&returnUrl={Uri.EscapeDataString(safeReturn)}");
    }
    private async Task<TokenPairResult> IssueAndPersistTokensAsync(ApplicationUser user, Guid? familyId, CancellationToken ct)
    {
        var pair = jwtService.GenerateTokenPair(user);
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = pair.RefreshTokenHash,
            TokenFamilyId = familyId ?? Guid.NewGuid(),
            ExpiresAtUtc = pair.RefreshTokenExpiresUtc,
            CreatedByIp = GetClientIp()
        });
        await db.SaveChangesAsync(ct);
        SetRefreshCookie(pair.RawRefreshToken, pair.RefreshTokenExpiresUtc);
        return pair;
    }
    private void SetRefreshCookie(string rawToken, DateTime expiresUtc)
    {
        Response.Cookies.Append(RefreshCookieName, rawToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Expires = expiresUtc,
            Path = "/api/v1/auth"
        });
    }
    private Guid? GetCurrentUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(raw, out var id) ? id : null;
    }
    private string GetClientIp() =>
        HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    private async Task RecordAuditAsync(Guid? userId, string eventType, string severity, int statusCode, string details, CancellationToken ct)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            EventType = eventType,
            Severity = severity,
            IpAddress = GetClientIp(),
            UserAgent = Request.Headers.UserAgent.ToString().Length > 200
                ? Request.Headers.UserAgent.ToString()[..200]
                : Request.Headers.UserAgent.ToString(),
            ResourcePath = Request.Path.ToString(),
            StatusCode = statusCode,
            Details = details
        });
        await db.SaveChangesAsync(ct);
    }
    private static string HashSha256(string raw) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));

    private static List<string> GenerateAndStoreRecoveryCodes(ApplicationUser user)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var plainCodes = new List<string>(8);
        var hashes = new List<string>(8);
        for (var i = 0; i < 8; i++)
        {
            var chars = new char[8];
            var bytes = RandomNumberGenerator.GetBytes(8);
            for (var j = 0; j < 8; j++)
                chars[j] = alphabet[bytes[j] % alphabet.Length];
            var code = $"TM-{new string(chars, 0, 4)}-{new string(chars, 4, 4)}";
            plainCodes.Add(code);
            hashes.Add(HashSha256(code.Replace("-", "").ToUpperInvariant()));
        }
        user.EncryptedMfaRecoveryCodesJson = JsonSerializer.Serialize(hashes);
        return plainCodes;
    }

    private static bool TryConsumeRecoveryCode(ApplicationUser user, string? rawCode)
    {
        if (string.IsNullOrWhiteSpace(rawCode) || string.IsNullOrWhiteSpace(user.EncryptedMfaRecoveryCodesJson))
            return false;
        var normalized = rawCode.Replace("-", "").Replace(" ", "").Trim().ToUpperInvariant();
        if (normalized.Length < 8) return false;
        var hash = HashSha256(normalized);
        List<string>? hashes;
        try
        {
            hashes = JsonSerializer.Deserialize<List<string>>(user.EncryptedMfaRecoveryCodesJson);
        }
        catch
        {
            return false;
        }
        if (hashes is null || hashes.Count == 0) return false;
        var idx = hashes.FindIndex(h => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(h), Encoding.UTF8.GetBytes(hash)));
        if (idx < 0) return false;
        hashes.RemoveAt(idx);
        user.EncryptedMfaRecoveryCodesJson = JsonSerializer.Serialize(hashes);
        return true;
    }

    private static UserProfileDto ToProfile(ApplicationUser u) => new(
        u.Id,
        u.FullName,
        u.Email,
        u.Role,
        u.Organization,
        u.AuthProvider,
        !string.IsNullOrEmpty(u.GoogleSubjectId),
        !string.IsNullOrEmpty(u.MetaSubjectId),
        u.TwoFactorEnabled,
        u.CreatedAtUtc,
        u.LastLoginAtUtc,
        !string.IsNullOrEmpty(u.MicrosoftSubjectId));
    private static AuthResponse ToAuthResponse(ApplicationUser u, TokenPairResult t) => new(
        t.AccessToken,
        t.AccessTokenExpiresUtc,
        t.RawRefreshToken,
        ToProfile(u));
}