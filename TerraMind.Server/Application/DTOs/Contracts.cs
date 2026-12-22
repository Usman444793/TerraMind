using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
namespace TerraMind.Server.Application.DTOs;
public sealed class RegisterRequest
{
    [Required, StringLength(120, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;
    [Required, EmailAddress, StringLength(200)]
    public string Email { get; set; } = string.Empty;
    [Required, StringLength(128, MinimumLength = 10)]
    public string Password { get; set; } = string.Empty;
    [StringLength(160)]
    public string? Organization { get; set; }
    [StringLength(40)]
    public string? ContactPhone { get; set; }
}
public sealed class LoginRequest
{
    [Required, EmailAddress, StringLength(200)]
    public string Email { get; set; } = string.Empty;
    [Required, StringLength(128, MinimumLength = 6)]
    public string Password { get; set; } = string.Empty;
    [StringLength(24)]
    public string? TotpCode { get; set; }
}
public sealed class TotpCodeRequest
{
    [Required, StringLength(24, MinimumLength = 6)]
    public string Code { get; set; } = string.Empty;
}
public sealed class PasswordResetRequestDto
{
    [Required, EmailAddress, StringLength(200)]
    public string Email { get; set; } = string.Empty;
}
public sealed class PasswordResetConfirmDto
{
    [Required, EmailAddress, StringLength(200)]
    public string Email { get; set; } = string.Empty;
    [Required, StringLength(128, MinimumLength = 8)]
    public string ResetToken { get; set; } = string.Empty;
    [Required, StringLength(128, MinimumLength = 10)]
    public string NewPassword { get; set; } = string.Empty;
}
public sealed class GeoClimateQueryRequest
{
    [Range(-85, 85)]
    public double Latitude { get; set; }
    [Range(-180, 180)]
    public double Longitude { get; set; }
}
public sealed class RefreshRequest
{
    public string? RefreshToken { get; set; }
}
public sealed record UserProfileDto(
    Guid Id,
    string FullName,
    string Email,
    string Role,
    string? Organization,
    string AuthProvider,
    bool HasGoogleLinked,
    bool HasMetaLinked,
    bool TwoFactorEnabled,
    DateTime CreatedAtUtc,
    DateTime? LastLoginAtUtc,
    bool HasMicrosoftLinked = false);
public sealed record AuthResponse(
    string AccessToken,
    DateTime AccessTokenExpiresUtc,
    string RefreshToken,
    UserProfileDto User);
public sealed class AnalyzeSoilRequest
{
    [StringLength(64)]
    public string? SampleCode { get; set; }
    [StringLength(120)]
    public string? Region { get; set; }
    [Range(0, 400)]
    public double Nitrogen { get; set; }
    [Range(0, 300)]
    public double Phosphorus { get; set; }
    [Range(0, 400)]
    public double Potassium { get; set; }
    [Range(-10, 60)]
    public double Temperature { get; set; }
    [Range(0, 100)]
    public double Humidity { get; set; }
    [Range(2.5, 11.5)]
    public double Ph { get; set; }
    [Range(0, 5000)]
    public double Rainfall { get; set; }
    [Range(0, 25)]
    public double Ec { get; set; } = 1.2;
    [Range(0, 45)]
    public double OrganicCarbon { get; set; } = 0.75;
    [Required, RegularExpression("^(Loamy|Clay|Sandy|Silty|Alluvial)$")]
    public string SoilTexture { get; set; } = "Loamy";
    [Required, RegularExpression("^(Kharif|Rabi|Zaid|Perennial)$")]
    public string Season { get; set; } = "Kharif";
    [StringLength(1200)]
    public string? FieldNotes { get; set; }
    [StringLength(120)]
    public string? PlotIdentifier { get; set; }
    public bool GenerateAiAdvisory { get; set; } = true;
    [RegularExpression("^(en|ur)$")]
    public string Language { get; set; } = "en";
    [RegularExpression("^(PKR|USD)$")]
    public string Currency { get; set; } = "PKR";
    public EnvironmentalTelemetryDto? EnvironmentalTelemetry { get; set; }

    // Extended Laboratory Chemistry & Physical Parameters (EXPLICIT MISSINGNESS: null != 0!)
    [Range(0, 150)] public double? Sar { get; set; }
    [Range(0, 100)] public double? EspPct { get; set; }
    [Range(0, 120)] public double? CecCmolKg { get; set; }
    [Range(0, 80)] public double? CaCo3Pct { get; set; }
    [Range(0, 100)] public double? ZincMgKg { get; set; }
    [Range(0, 500)] public double? IronMgKg { get; set; }
    [Range(0, 50)] public double? BoronMgKg { get; set; }
    [Range(0, 100)] public double? SandPct { get; set; }
    [Range(0, 100)] public double? SiltPct { get; set; }
    [Range(0, 100)] public double? ClayPct { get; set; }
    [Range(0.4, 2.4)] public double? BulkDensityGCm3 { get; set; }
    [Range(5, 300)] public double? SoilDepthCm { get; set; }
    [Range(1, 80)] public double? WaterHoldingCapacityPct { get; set; }

    // LIMS Analytical Methods & Provenance Metadata
    [StringLength(160)] public string? LabName { get; set; }
    [StringLength(64)] public string? PhMethod { get; set; }
    [StringLength(64)] public string? PhosphorusMethod { get; set; }
    [StringLength(64)] public string? PotassiumMethod { get; set; }
    [StringLength(80)] public string? DataProvenance { get; set; }

    // Irrigation Source & Water Quality (FAO Irrigation & Drainage Paper 29 / WAPDA Standards)
    [RegularExpression("^(canal|tubewell|conjunctive|drip|sprinkler|rainfed)$")]
    public string? IrrigationSource { get; set; }
    [Range(0, 20)] public double? WaterEcDsM { get; set; }
    [Range(0, 60)] public double? WaterSar { get; set; }
    [Range(0, 25)] public double? WaterRscMeqL { get; set; }
}

public sealed class AgronomistApprovalRequest
{
    [Required, RegularExpression("^(Verified|Expert_Approved|Flagged_Reclaim|Rejected)$")]
    public string QcStatus { get; set; } = "Expert_Approved";
    [StringLength(1000)]
    public string? Notes { get; set; }
}

public sealed class RecordOutcomeFeedbackRequest
{
    public bool FollowedRecommendation { get; set; } = true;
    [StringLength(80)] public string? ActualCropPlanted { get; set; }
    [Range(0, 1000)] public double? ActualUreaKgHa { get; set; }
    [Range(0, 1000)] public double? ActualDapKgHa { get; set; }
    [Range(0, 1000)] public double? ActualMopKgHa { get; set; }
    [Range(0, 50)] public double? ActualAmendmentTonsHa { get; set; }
    [Range(0, 5_000_000)] public double? ActualInputCostPerHa { get; set; }
    [Range(0, 100)] public double? ActualHarvestedYieldTHa { get; set; }
    [Range(0, 100)] public double? PredictedYieldTHa { get; set; }
    [Range(2.5, 11.5)] public double? PostSeasonPh { get; set; }
    [Range(0, 30)] public double? PostSeasonEc { get; set; }
    [Range(0, 100)] public double? PostSeasonEspPct { get; set; }
    [RegularExpression("^(Pending|Agreed|Partially_Agreed|Disagreed)$")] public string AgronomistVerdict { get; set; } = "Pending";
    [RegularExpression("^(PKR|USD)$")] public string Currency { get; set; } = "PKR";
    [StringLength(1200)] public string? OutcomeNotes { get; set; }
}
public sealed class EnvironmentalTelemetryDto
{
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? ResolvedLocation { get; set; }
    public string? Mode { get; set; }
    public double? SoilTemperatureC { get; set; }
    public double? SoilMoistureM3M3 { get; set; }
    public double? EvapotranspirationEt0MmDay { get; set; }
    public double? SolarRadiationMjM2Day { get; set; }
    public double? WindSpeedMs { get; set; }
    public double? DewPointC { get; set; }
    public double? VaporPressureDeficitKpa { get; set; }
    public double? EstimatedVegetationVigorIndex { get; set; }
    public string? MoistureStatus { get; set; }
    public List<string>? Sources { get; set; }
}
public sealed class VectorSearchRequest
{
    [Range(0, 400)] public double Nitrogen { get; set; }
    [Range(0, 300)] public double Phosphorus { get; set; }
    [Range(0, 400)] public double Potassium { get; set; }
    [Range(-10, 60)] public double Temperature { get; set; } = 24.0;
    [Range(0, 100)] public double Humidity { get; set; } = 70.0;
    [Range(2.5, 11.5)] public double Ph { get; set; } = 6.7;
    [Range(0, 5000)] public double Rainfall { get; set; } = 120.0;
    [Range(0, 25)] public double Ec { get; set; } = 1.2;
    [Range(0, 10)] public double OrganicCarbon { get; set; } = 0.75;
    [RegularExpression("^(Loamy|Clay|Sandy|Silty|Alluvial)$")] public string SoilTexture { get; set; } = "Loamy";
    [RegularExpression("^(Kharif|Rabi|Zaid|Perennial)$")] public string Season { get; set; } = "Kharif";
    [Range(1, 20)] public int TopK { get; set; } = 5;
}
public sealed class GenerateAdvisoryRequest
{
    [Required]
    public Guid SoilSampleId { get; set; }
    [StringLength(800)]
    public string? Question { get; set; }
    [RegularExpression("^(en|ur)$")]
    public string Language { get; set; } = "en";
    [RegularExpression("^(PKR|USD)$")]
    public string Currency { get; set; } = "PKR";
    [StringLength(40)]
    public string? TargetCrop { get; set; }
    public EnvironmentalTelemetryDto? EnvironmentalTelemetry { get; set; }
}
public sealed class AiCropCandidate
{
    [JsonPropertyName("crop")] public string Crop { get; set; } = string.Empty;
    [JsonPropertyName("confidence")] public double Confidence { get; set; }
    [JsonPropertyName("absolute_suitability_pct")] public double? AbsoluteSuitabilityPct { get; set; }
    [JsonPropertyName("suitability_tier")] public string? SuitabilityTier { get; set; }
    [JsonPropertyName("tie_band")] public string? TieBand { get; set; }
    [JsonPropertyName("rank")] public int Rank { get; set; }
    [JsonPropertyName("is_provisional")] public bool IsProvisional { get; set; }
    [JsonPropertyName("scientific_name")] public string? ScientificName { get; set; }
    [JsonPropertyName("primary_limiting_factor")] public string? PrimaryLimitingFactor { get; set; }
    [JsonPropertyName("evidence_level")] public string? EvidenceLevel { get; set; }
    [JsonPropertyName("threshold_source")] public string? ThresholdSource { get; set; }
    [JsonPropertyName("suitability_factors")] public Dictionary<string, double>? SuitabilityFactors { get; set; }
}
public sealed class AiShapAttribution
{
    [JsonPropertyName("feature")] public string Feature { get; set; } = string.Empty;
    [JsonPropertyName("display_name")] public string DisplayName { get; set; } = string.Empty;
    [JsonPropertyName("raw_value")] public double RawValue { get; set; }
    [JsonPropertyName("shap_value")] public double ShapValue { get; set; }
    [JsonPropertyName("direction")] public string Direction { get; set; } = "positive";
}
public sealed class AiPredictionResponse
{
    [JsonPropertyName("fertility_class")] public string FertilityClass { get; set; } = "Moderate";
    [JsonPropertyName("fertility_confidence")] public double FertilityConfidence { get; set; }
    [JsonPropertyName("fertility_probabilities")] public Dictionary<string, double> FertilityProbabilities { get; set; } = new();
    [JsonPropertyName("soil_health_score")] public double SoilHealthScore { get; set; }
    [JsonPropertyName("recommendation_status")] public string RecommendationStatus { get; set; } = "STANDARD_BENCHMARK";
    [JsonPropertyName("soil_constraints")] public Dictionary<string, object>? SoilConstraints { get; set; }
    [JsonPropertyName("top_crops")] public List<AiCropCandidate> TopCrops { get; set; } = new();
    [JsonPropertyName("shap_crop_attributions")] public List<AiShapAttribution> ShapCropAttributions { get; set; } = new();
    [JsonPropertyName("shap_fertility_attributions")] public List<AiShapAttribution> ShapFertilityAttributions { get; set; } = new();
    [JsonPropertyName("embedding_128d")] public float[] Embedding128d { get; set; } = [];
    [JsonPropertyName("ood_assessment")] public object? OodAssessment { get; set; }
    [JsonPropertyName("model_metadata")] public Dictionary<string, object> ModelMetadata { get; set; } = new();
}
public sealed class AiAdvisoryPayload
{
    [JsonPropertyName("language")] public string Language { get; set; } = "en";
    [JsonPropertyName("engine_mode")] public string EngineMode { get; set; } = "mcp_agronomic_engine";
    [JsonPropertyName("model_used")] public string ModelUsed { get; set; } = "gemini-2.5-flash";
    [JsonPropertyName("advisory_markdown")] public string AdvisoryMarkdown { get; set; } = string.Empty;
    [JsonPropertyName("voice_summary_text")] public string? VoiceSummaryText { get; set; }
    [JsonPropertyName("fertilizer_prescription")] public object? FertilizerPrescription { get; set; }
    [JsonPropertyName("salinity_assessment")] public object? SalinityAssessment { get; set; }
    [JsonPropertyName("economic_roi")] public object? EconomicRoi { get; set; }
    [JsonPropertyName("literature_references")] public object? LiteratureReferences { get; set; }
    [JsonPropertyName("mcp_tool_trace")] public object? McpToolTrace { get; set; }
}
public sealed class AiAdvisoryEnvelope
{
    [JsonPropertyName("prediction")] public AiPredictionResponse Prediction { get; set; } = new();
    [JsonPropertyName("advisory")] public AiAdvisoryPayload Advisory { get; set; } = new();
}