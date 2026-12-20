namespace TerraMind.Server.Domain.Entities;
public sealed class SoilSample
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public ApplicationUser User { get; set; } = null!;

    public string SampleCode { get; set; } = $"TM-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
    public string? Region { get; set; }
    public double Nitrogen { get; set; }
    public double Phosphorus { get; set; }
    public double Potassium { get; set; }
    public double Temperature { get; set; }
    public double Humidity { get; set; }
    public double Ph { get; set; }
    public double Rainfall { get; set; }
    public double Ec { get; set; } = 1.2;
    public double OrganicCarbon { get; set; } = 0.75;
    public string SoilTexture { get; set; } = "Loamy";
    public string Season { get; set; } = "Kharif";

    // Extended Laboratory Chemistry & Physical Parameters (EXPLICIT MISSINGNESS: null != 0!)
    public double? Sar { get; set; }
    public double? EspPct { get; set; }
    public double? CecCmolKg { get; set; }
    public double? CaCo3Pct { get; set; }
    public double? ZincMgKg { get; set; }
    public double? IronMgKg { get; set; }
    public double? BoronMgKg { get; set; }
    public double? SandPct { get; set; }
    public double? SiltPct { get; set; }
    public double? ClayPct { get; set; }
    public double? BulkDensityGCm3 { get; set; }
    public double? SoilDepthCm { get; set; }
    public double? WaterHoldingCapacityPct { get; set; }

    // LIMS Metadata, Analytical Methods & Agronomist Governance
    public string? LabName { get; set; }
    public string? PhMethod { get; set; }
    public string? PhosphorusMethod { get; set; }
    public string? PotassiumMethod { get; set; }
    public string DataProvenance { get; set; } = "Lab_Entered";
    public string QcStatus { get; set; } = "Pending_QC";
    public string RecommendationStatus { get; set; } = "STANDARD_BENCHMARK";
    public string? SoilConstraintsJson { get; set; }
    public bool AgronomistReviewRequired { get; set; }
    public string? AgronomistApprovalNotes { get; set; }
    public Guid? ApprovedByUserId { get; set; }
    public DateTime? ApprovedAtUtc { get; set; }
    public string ModelVersionUsed { get; set; } = "terramind-ml-v2.0.0-dev";
    public string RuleEngineVersion { get; set; } = "TM-AGRO-2.0.0";

    public string? EncryptedFieldNotes { get; set; }
    public string? EncryptedPlotIdentifier { get; set; }
    public string FertilityClass { get; set; } = "Moderate";
    public double FertilityConfidence { get; set; }
    public double SoilHealthScore { get; set; }
    public string TopRecommendedCrop { get; set; } = string.Empty;
    public double TopCropConfidence { get; set; }
    public string TopCropsJson { get; set; } = "[]";
    public string FertilityProbabilitiesJson { get; set; } = "{}";
    public string ShapCropJson { get; set; } = "[]";
    public string ShapFertilityJson { get; set; } = "[]";
    public string ModelMetadataJson { get; set; } = "{}";
    public string? EnvironmentalTelemetryJson { get; set; }
    public string? EmbeddingVectorLiteral { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<AdvisoryReport> AdvisoryReports { get; set; } = new List<AdvisoryReport>();
    public ICollection<RecommendationFeedback> OutcomeFeedbacks { get; set; } = new List<RecommendationFeedback>();
}
