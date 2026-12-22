namespace TerraMind.Server.Domain.Entities;

/// <summary>
/// Tracks farmer adoption, actual inputs applied, and real harvested yield outcomes
/// against TerraMind's AI recommendations — creating a governed empirical feedback loop.
/// </summary>
public sealed class RecommendationFeedback
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid SoilSampleId { get; set; }
    public SoilSample SoilSample { get; set; } = null!;
    public Guid UserId { get; set; }

    public bool FollowedRecommendation { get; set; }
    public string? ActualCropPlanted { get; set; }
    public double? ActualUreaKgHa { get; set; }
    public double? ActualDapKgHa { get; set; }
    public double? ActualMopKgHa { get; set; }
    public double? ActualAmendmentTonsHa { get; set; }
    public double? ActualInputCostPerHa { get; set; }
    public double? ActualHarvestedYieldTHa { get; set; }
    public double? PredictedYieldTHa { get; set; }
    public double? PostSeasonPh { get; set; }
    public double? PostSeasonEc { get; set; }
    public double? PostSeasonEspPct { get; set; }
    public string AgronomistVerdict { get; set; } = "Pending";
    public string Currency { get; set; } = "PKR";
    public string? EncryptedOutcomeNotes { get; set; }
    public string VerificationStatus { get; set; } = "Farmer_Reported";
    public DateTime RecordedAtUtc { get; set; } = DateTime.UtcNow;
}
