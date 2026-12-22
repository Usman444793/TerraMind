using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using TerraMind.Server.Domain.Entities;
using TerraMind.Server.Infrastructure.Security;

namespace TerraMind.Server.Infrastructure.Persistence;

public sealed class TerraMindDbContext : DbContext
{
    private readonly IAtRestEncryptionService _encryption;

    public TerraMindDbContext(
        DbContextOptions<TerraMindDbContext> options,
        IAtRestEncryptionService encryption) : base(options)
    {
        _encryption = encryption;
    }

    public DbSet<ApplicationUser> Users => Set<ApplicationUser>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<SoilSample> SoilSamples => Set<SoilSample>();
    public DbSet<AdvisoryReport> AdvisoryReports => Set<AdvisoryReport>();
    public DbSet<RecommendationFeedback> RecommendationFeedbacks => Set<RecommendationFeedback>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // AES-256-GCM transparent column-level encryption at rest
        var nullableEncryptedConverter = new ValueConverter<string?, string?>(
            v => _encryption.Encrypt(v),
            v => _encryption.Decrypt(v));

        var requiredEncryptedConverter = new ValueConverter<string, string>(
            v => _encryption.Encrypt(v) ?? string.Empty,
            v => _encryption.Decrypt(v) ?? string.Empty);

        modelBuilder.Entity<ApplicationUser>(entity =>
        {
            entity.HasKey(u => u.Id);
            entity.HasIndex(u => u.NormalizedEmail).IsUnique();
            entity.HasIndex(u => u.GoogleSubjectId).IsUnique().HasFilter("\"GoogleSubjectId\" IS NOT NULL");
            entity.HasIndex(u => u.MetaSubjectId).IsUnique().HasFilter("\"MetaSubjectId\" IS NOT NULL");
            entity.HasIndex(u => u.MicrosoftSubjectId).IsUnique().HasFilter("\"MicrosoftSubjectId\" IS NOT NULL");

            entity.Property(u => u.FullName).HasMaxLength(120).IsRequired();
            entity.Property(u => u.Email).HasMaxLength(200).IsRequired();
            entity.Property(u => u.NormalizedEmail).HasMaxLength(200).IsRequired();
            entity.Property(u => u.Role).HasMaxLength(40).IsRequired();
            entity.Property(u => u.AuthProvider).HasMaxLength(40).IsRequired();
            entity.Property(u => u.Organization).HasMaxLength(160);
            entity.Property(u => u.EncryptedContactPhone).HasConversion(nullableEncryptedConverter);
            entity.Property(u => u.EncryptedTotpSecret).HasConversion(nullableEncryptedConverter);
            entity.Property(u => u.EncryptedMfaRecoveryCodesJson).HasConversion(nullableEncryptedConverter);
        });

        modelBuilder.Entity<RefreshToken>(entity =>
        {
            entity.HasKey(rt => rt.Id);
            entity.HasIndex(rt => rt.TokenHash).IsUnique();
            entity.HasIndex(rt => rt.TokenFamilyId);
            entity.Property(rt => rt.TokenHash).HasMaxLength(128).IsRequired();
            entity.HasOne(rt => rt.User)
                  .WithMany(u => u.RefreshTokens)
                  .HasForeignKey(rt => rt.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SoilSample>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.HasIndex(s => s.SampleCode).IsUnique();
            entity.HasIndex(s => new { s.UserId, s.CreatedAtUtc });
            entity.HasIndex(s => s.FertilityClass);

            entity.Property(s => s.SampleCode).HasMaxLength(64).IsRequired();
            entity.Property(s => s.Region).HasMaxLength(120);
            entity.Property(s => s.SoilTexture).HasMaxLength(40).IsRequired();
            entity.Property(s => s.Season).HasMaxLength(40).IsRequired();
            entity.Property(s => s.FertilityClass).HasMaxLength(100).IsRequired();
            entity.Property(s => s.TopRecommendedCrop).HasMaxLength(64).IsRequired();
            entity.Property(s => s.LabName).HasMaxLength(160);
            entity.Property(s => s.PhMethod).HasMaxLength(64);
            entity.Property(s => s.PhosphorusMethod).HasMaxLength(64);
            entity.Property(s => s.PotassiumMethod).HasMaxLength(64);
            entity.Property(s => s.DataProvenance).HasMaxLength(80).IsRequired();
            entity.Property(s => s.QcStatus).HasMaxLength(64).IsRequired();
            entity.Property(s => s.RecommendationStatus).HasMaxLength(80).IsRequired();
            entity.Property(s => s.ModelVersionUsed).HasMaxLength(80).IsRequired();
            entity.Property(s => s.RuleEngineVersion).HasMaxLength(64).IsRequired();

            // Encrypted PII & field notes at rest
            entity.Property(s => s.EncryptedFieldNotes).HasConversion(nullableEncryptedConverter);
            entity.Property(s => s.EncryptedPlotIdentifier).HasConversion(nullableEncryptedConverter);

            entity.HasOne(s => s.User)
                  .WithMany(u => u.SoilSamples)
                  .HasForeignKey(s => s.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecommendationFeedback>(entity =>
        {
            entity.HasKey(f => f.Id);
            entity.HasIndex(f => new { f.SoilSampleId, f.RecordedAtUtc });
            entity.Property(f => f.ActualCropPlanted).HasMaxLength(80);
            entity.Property(f => f.AgronomistVerdict).HasMaxLength(40).IsRequired();
            entity.Property(f => f.Currency).HasMaxLength(12).IsRequired();
            entity.Property(f => f.VerificationStatus).HasMaxLength(64).IsRequired();
            entity.Property(f => f.EncryptedOutcomeNotes).HasConversion(nullableEncryptedConverter);

            entity.HasOne(f => f.SoilSample)
                  .WithMany(s => s.OutcomeFeedbacks)
                  .HasForeignKey(f => f.SoilSampleId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AdvisoryReport>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.HasIndex(a => new { a.SoilSampleId, a.CreatedAtUtc });
            entity.Property(a => a.EngineMode).HasMaxLength(64).IsRequired();
            entity.Property(a => a.ModelUsed).HasMaxLength(100).IsRequired();
            entity.Property(a => a.UserQuestion).HasMaxLength(800);
            entity.Property(a => a.EncryptedAdvisoryMarkdown).HasConversion(requiredEncryptedConverter);

            entity.HasOne(a => a.SoilSample)
                  .WithMany(s => s.AdvisoryReports)
                  .HasForeignKey(a => a.SoilSampleId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(l => l.Id);
            entity.HasIndex(l => l.CreatedAtUtc);
            entity.HasIndex(l => l.EventType);
            entity.Property(l => l.EventType).HasMaxLength(80).IsRequired();
            entity.Property(l => l.Severity).HasMaxLength(24).IsRequired();
            entity.Property(l => l.IpAddress).HasMaxLength(64).IsRequired();
            entity.Property(l => l.ResourcePath).HasMaxLength(256).IsRequired();

            entity.HasOne(l => l.User)
                  .WithMany(u => u.AuditLogs)
                  .HasForeignKey(l => l.UserId)
                  .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
