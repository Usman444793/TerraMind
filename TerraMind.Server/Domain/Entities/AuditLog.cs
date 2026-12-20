namespace TerraMind.Server.Domain.Entities;
public sealed class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? UserId { get; set; }
    public ApplicationUser? User { get; set; }
    public string EventType { get; set; } = string.Empty;
    public string Severity { get; set; } = "Info";
    public string IpAddress { get; set; } = "unknown";
    public string? UserAgent { get; set; }
    public string ResourcePath { get; set; } = string.Empty;
    public int StatusCode { get; set; }
    public string Details { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}