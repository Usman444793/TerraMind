namespace TerraMind.Server.Domain.Entities;
public sealed class ApplicationUser
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string NormalizedEmail { get; set; } = string.Empty;
    public string? PasswordHash { get; set; }
    public string Role { get; set; } = "Agronomist";
    public string? Organization { get; set; }
    public string? GoogleSubjectId { get; set; }
    public string? MetaSubjectId { get; set; }
    public string? MicrosoftSubjectId { get; set; }
    public string AuthProvider { get; set; } = "Local";
    public string? EncryptedContactPhone { get; set; }
    public string? EncryptedTotpSecret { get; set; }
    public string? EncryptedMfaRecoveryCodesJson { get; set; }
    public string? PasswordResetTokenHash { get; set; }
    public DateTime? PasswordResetExpiresUtc { get; set; }
    public bool TwoFactorEnabled { get; set; }
    public int FailedLoginAttempts { get; set; }
    public DateTime? LockoutEndUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? LastLoginAtUtc { get; set; }
    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
    public ICollection<SoilSample> SoilSamples { get; set; } = new List<SoilSample>();
    public ICollection<AuditLog> AuditLogs { get; set; } = new List<AuditLog>();
}
