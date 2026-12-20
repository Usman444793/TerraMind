namespace TerraMind.Server.Domain.Entities;
public sealed class AdvisoryReport
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SoilSampleId { get; set; }
    public SoilSample SoilSample { get; set; } = null!;
    public Guid UserId { get; set; }

    public string? UserQuestion { get; set; }
    public string Language { get; set; } = "en";
    public string EngineMode { get; set; } = "mcp_agronomic_engine";
    public string ModelUsed { get; set; } = "gemini-4-hydrogen";
    public string EncryptedAdvisoryMarkdown { get; set; } = string.Empty;
    public string? VoiceSummaryText { get; set; }
    public string FertilizerPrescriptionJson { get; set; } = "{}";
    public string SalinityAssessmentJson { get; set; } = "{}";
    public string EconomicRoiJson { get; set; } = "{}";
    public string LiteratureReferencesJson { get; set; } = "[]";
    public string McpToolTraceJson { get; set; } = "[]";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}
