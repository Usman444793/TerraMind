using System.Text;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using TerraMind.Server.Application.DTOs;
using TerraMind.Server.Domain.Entities;
using TerraMind.Server.Infrastructure.AI;
using TerraMind.Server.Infrastructure.Persistence;
using TerraMind.Server.Infrastructure.Reporting;
using TerraMind.Server.Infrastructure.Security;

namespace TerraMind.Tests;

[TestFixture]
public sealed class PgVectorAndEncryptionIntegrationTests
{
    [Test]
    public void PgVectorHelper_CosineSimilarityAndLiteralRoundTrip_AreMathematicallyExact()
    {
        var v1 = new float[] { 1f, 0f, 0f, 0f };
        var v2 = new float[] { 1f, 0f, 0f, 0f };
        var ortho = new float[] { 0f, 1f, 0f, 0f };
        var opposite = new float[] { -1f, 0f, 0f, 0f };

        Assert.That(PgVectorStoreHelper.CosineSimilarity(v1, v2), Is.EqualTo(1.0).Within(1e-6));
        Assert.That(PgVectorStoreHelper.CosineSimilarity(v1, ortho), Is.EqualTo(0.0).Within(1e-6));
        Assert.That(PgVectorStoreHelper.CosineSimilarity(v1, opposite), Is.EqualTo(-1.0).Within(1e-6));

        var sample128 = Enumerable.Range(0, 128).Select(i => (float)Math.Sin(i * 0.1)).ToArray();
        var literal = PgVectorStoreHelper.ToVectorLiteral(sample128);
        Assert.That(literal, Does.StartWith("["));
        Assert.That(literal, Does.EndWith("]"));

        var parsed = PgVectorStoreHelper.ParseVectorLiteral(literal);
        Assert.That(parsed.Length, Is.EqualTo(128));
        Assert.That(PgVectorStoreHelper.CosineSimilarity(sample128, parsed), Is.EqualTo(1.0).Within(1e-5));
    }

    [Test]
    public async Task EfCoreValueConverter_EncryptsSensitiveColumnsWithAes256Gcm()
    {
        var enc = new AesGcmEncryptionService("CounterVerification-AES256-GCM-Key-2026!!");
        var options = new DbContextOptionsBuilder<TerraMindDbContext>()
            .UseInMemoryDatabase($"EncProof_{Guid.NewGuid():N}")
            .Options;

        await using var db = new TerraMindDbContext(options, enc);

        // Counter-verify EF Core model metadata attaches AES-256-GCM ValueConverters to every sensitive column
        var encryptedColumns = new[]
        {
            (typeof(ApplicationUser), nameof(ApplicationUser.EncryptedContactPhone), "+92-333-4445556"),
            (typeof(SoilSample), nameof(SoilSample.EncryptedFieldNotes), "Confidential farmer plot coordinates 31.45N 73.13E"),
            (typeof(SoilSample), nameof(SoilSample.EncryptedPlotIdentifier), "SECRET-PLOT-77"),
            (typeof(AdvisoryReport), nameof(AdvisoryReport.EncryptedAdvisoryMarkdown), "## Confidential Advisory Markdown")
        };

        foreach (var (entityType, propName, sampleSecret) in encryptedColumns)
        {
            var converter = db.Model.FindEntityType(entityType)?.FindProperty(propName)?.GetValueConverter();
            Assert.That(converter, Is.Not.Null, $"{entityType.Name}.{propName} must have an AES-256-GCM ValueConverter");

            var providerCiphertext = converter!.ConvertToProvider(sampleSecret) as string;
            Assert.That(providerCiphertext, Is.Not.Null);
            Assert.That(providerCiphertext, Does.StartWith("v1:"));
            Assert.That(providerCiphertext, Does.Not.Contain(sampleSecret));

            var roundTripped = converter.ConvertFromProvider(providerCiphertext) as string;
            Assert.That(roundTripped, Is.EqualTo(sampleSecret));
        }

        // End-to-end persistence round-trip verification
        var user = new ApplicationUser
        {
            FullName = "Prof. Soil Scientist",
            Email = "prof@terramind.ai",
            NormalizedEmail = "PROF@TERRAMIND.AI",
            EncryptedContactPhone = "+92-333-4445556"
        };
        db.Users.Add(user);
        db.SoilSamples.Add(new SoilSample
        {
            UserId = user.Id,
            SampleCode = "TM-ENC-PROOF-01",
            TopRecommendedCrop = "wheat",
            EncryptedFieldNotes = "Confidential farmer plot coordinates 31.45N 73.13E",
            EncryptedPlotIdentifier = "SECRET-PLOT-77"
        });
        await db.SaveChangesAsync();

        var loaded = await db.SoilSamples.AsNoTracking().FirstAsync(s => s.SampleCode == "TM-ENC-PROOF-01");
        Assert.That(loaded.EncryptedFieldNotes, Is.EqualTo("Confidential farmer plot coordinates 31.45N 73.13E"));
        Assert.That(loaded.EncryptedPlotIdentifier, Is.EqualTo("SECRET-PLOT-77"));
    }

    [Test]
    public void QuestPdfService_HandlesMinimalAndExtremeSalineSamplesGracefully()
    {
        var pdf = new SoilReportPdfService();
        var extremeSample = new SoilSample
        {
            SampleCode = "TM-EXTREME-99",
            Region = "Hyper-Saline Basin",
            Nitrogen = 12,
            Phosphorus = 8,
            Potassium = 15,
            Ph = 9.3,
            Ec = 7.4,
            OrganicCarbon = 0.18,
            SoilTexture = "Sandy",
            Season = "Zaid",
            FertilityClass = "Marginal / Saline-Sodic Risk",
            SoilHealthScore = 18.5,
            TopRecommendedCrop = "cotton",
            TopCropConfidence = 0.72,
            TopCropsJson = """[{"crop":"cotton","confidence":0.72,"rank":1}]""",
            ShapFertilityJson = "[]"
        };

        var bytes = pdf.GenerateSoilReportPdf(extremeSample, null);
        Assert.That(bytes.Length, Is.GreaterThan(3000));
        Assert.That(Encoding.ASCII.GetString(bytes, 0, 5), Is.EqualTo("%PDF-"));

        // Verify NASA POWER + Open-Meteo environmental telemetry section renders cleanly into PDF
        extremeSample.EnvironmentalTelemetryJson = """
        {
          "latitude": 29.3956,
          "longitude": 71.6836,
          "resolvedLocation": "Bahawalpur, Punjab, Pakistan",
          "mode": "live-nasa-openmeteo",
          "soilTemperatureC": 27.4,
          "soilMoistureM3M3": 0.165,
          "evapotranspirationEt0MmDay": 6.42,
          "solarRadiationMjM2Day": 22.8,
          "windSpeedMs": 3.4,
          "dewPointC": 14.2,
          "vaporPressureDeficitKpa": 2.15,
          "estimatedVegetationVigorIndex": 0.41,
          "moistureStatus": "Dry — Immediate Irrigation Required"
        }
        """;
        var nasaPdfBytes = pdf.GenerateSoilReportPdf(extremeSample, null);
        Assert.That(nasaPdfBytes.Length, Is.GreaterThan(bytes.Length));
        Assert.That(Encoding.ASCII.GetString(nasaPdfBytes, 0, 5), Is.EqualTo("%PDF-"));
    }

    [Test]
    public void ScientificAgronomyEngine_SeparatesUltraAcidicFromSalineSodic_AndEnforcesFullCostRoiAndOodGate()
    {
        // Exact demo-video defect case: pH 2.55, EC 1.0, OC 0.45, SAR/ESP unmeasured
        var acidicReq = new TerraMind.Server.Application.DTOs.AnalyzeSoilRequest
        {
            Nitrogen = 45,
            Phosphorus = 25,
            Potassium = 30,
            Temperature = 26,
            Humidity = 65,
            Ph = 2.55,
            Rainfall = 110,
            Ec = 1.0,
            OrganicCarbon = 0.45,
            SoilTexture = "Loamy",
            Season = "Kharif"
        };

        var pred = TerraMind.Server.Infrastructure.AI.PythonAiClient.BuildFallbackPrediction(acidicReq);
        Assert.That(pred.FertilityClass, Does.Not.Contain("Saline-Sodic"));
        Assert.That(pred.FertilityClass, Is.EqualTo("Ultra-Acidic Soil Hazard"));
        Assert.That(pred.RecommendationStatus, Is.EqualTo("PROVISIONAL_REQUIRES_EXPERT_VERIFICATION"));
        Assert.That(pred.TopCrops.All(c => c.IsProvisional), Is.True);

        var diag = TerraMind.Server.Infrastructure.AI.ScientificAgronomyEngine.ClassifySoilConstraints(acidicReq);
        Assert.That(diag.SodicityMeasured, Is.False);
        Assert.That(diag.ConfirmedSodic, Is.False);
        Assert.That(diag.MissingParameters, Does.Contain("SAR"));
        Assert.That(diag.MissingParameters, Does.Contain("ESP (%)"));
        Assert.That(diag.HumanReviewRequired, Is.True);

        var rx = TerraMind.Server.Infrastructure.AI.ScientificAgronomyEngine.CalculatePrescription(acidicReq, "maize", diag);
        Assert.That(rx.FertAndAmendCostUsdHa, Is.GreaterThan(50.0));
        var rxJson = System.Text.Json.JsonSerializer.Serialize(rx.FullPrescriptionObject);
        Assert.That(rxJson, Does.Contain("Agricultural Lime"));
        Assert.That(rxJson, Does.Not.Contain("AMEND-GYPSUM-SODIC"));

        // Confirm Honest Farm ROI never hides PKR 0 production costs
        var roiObj = TerraMind.Server.Infrastructure.AI.ScientificAgronomyEngine.CalculateHonestFarmRoi(
            acidicReq, pred.TopCrops, diag, "PKR", isOod: true);
        var roiJson = System.Text.Json.JsonSerializer.Serialize(roiObj);
        Assert.That(roiJson, Does.Contain("\"is_provisional\":true"));
        Assert.That(roiJson, Does.Contain("\"cost_breakdown\""));
        Assert.That(roiJson, Does.Contain("\"break_even_yield_t_ha\""));
        Assert.That(roiJson, Does.Contain("\"worst_case_net_profit\""));
    }

    [Test]
    public void ScientificAgronomyEngine_PassesIndependentKnownAnswers_GypsumFormula_GaponMismatch_AndSeasonSeparation()
    {
        // 1. USDA Schoonover Gypsum Formula: ESP=20, target=10, CEC=15, depth=15cm, BD=1.4 -> 2.71 t/ha pure / 3.61 @ 75%
        var sodicReq = new TerraMind.Server.Application.DTOs.AnalyzeSoilRequest
        {
            Nitrogen = 90, Phosphorus = 40, Potassium = 40, Temperature = 26, Humidity = 65, Rainfall = 100,
            Ph = 9.0, Ec = 1.5, OrganicCarbon = 0.7, Sar = 18, EspPct = 20, CecCmolKg = 15, SoilDepthCm = 15, BulkDensityGCm3 = 1.4,
            SoilTexture = "Loamy", Season = "Rabi"
        };
        var sodicDiag = TerraMind.Server.Infrastructure.AI.ScientificAgronomyEngine.ClassifySoilConstraints(sodicReq);
        Assert.That(sodicDiag.ConfirmedSodic, Is.True);
        var sodicRx = TerraMind.Server.Infrastructure.AI.ScientificAgronomyEngine.CalculatePrescription(sodicReq, "wheat", sodicDiag);
        var sodicJson = System.Text.Json.JsonSerializer.Serialize(sodicRx.FullPrescriptionObject);
        Assert.That(sodicJson, Does.Contain("2.71"));
        Assert.That(sodicJson, Does.Contain("3.61"));

        // 2. SAR=25 vs ESP=5 chemical inconsistency trap
        var mismatchReq = new TerraMind.Server.Application.DTOs.AnalyzeSoilRequest
        {
            Nitrogen = 90, Phosphorus = 40, Potassium = 40, Temperature = 26, Humidity = 65, Rainfall = 100,
            Ph = 8.2, Ec = 3.0, OrganicCarbon = 0.8, Sar = 25, EspPct = 5, SoilTexture = "Loamy", Season = "Rabi"
        };
        var mismatchDiag = TerraMind.Server.Infrastructure.AI.ScientificAgronomyEngine.ClassifySoilConstraints(mismatchReq);
        Assert.That(mismatchDiag.HumanReviewRequired, Is.True);
        Assert.That(System.Text.Json.JsonSerializer.Serialize(mismatchDiag.Payload), Does.Contain("USDA-SAR-ESP-MISMATCH"));

        // 3. Case 8a (Rabi) vs Case 8b (Kharif) identical soil -> completely distinct seasonal crops
        var rabi = TerraMind.Server.Infrastructure.AI.PythonAiClient.BuildFallbackPrediction(new TerraMind.Server.Application.DTOs.AnalyzeSoilRequest
        {
            Nitrogen = 90, Phosphorus = 40, Potassium = 40, Temperature = 26, Humidity = 65, Rainfall = 100,
            Ph = 7.5, Ec = 1.0, OrganicCarbon = 1.0, Sar = 3, EspPct = 4, SoilTexture = "Loamy", Season = "Rabi"
        });
        var kharif = TerraMind.Server.Infrastructure.AI.PythonAiClient.BuildFallbackPrediction(new TerraMind.Server.Application.DTOs.AnalyzeSoilRequest
        {
            Nitrogen = 90, Phosphorus = 40, Potassium = 40, Temperature = 26, Humidity = 65, Rainfall = 100,
            Ph = 7.5, Ec = 1.0, OrganicCarbon = 1.0, Sar = 3, EspPct = 4, SoilTexture = "Loamy", Season = "Kharif"
        });
        Assert.That(new[] { "wheat", "barley", "chickpea", "mustard", "lentil" }, Does.Contain(rabi.TopCrops[0].Crop));
        Assert.That(new[] { "maize", "rice", "cotton", "sugarcane", "sorghum", "millet", "guar" }, Does.Contain(kharif.TopCrops[0].Crop));
    }

    [Test]
    public void Dimension2AndBacklogRules_EnforcedIdenticallyInDotNetEngine()
    {
        // 1. Sodicity tolerance: pulses never rank in Top-3 on Rabi sodic soil (pH 9.0, ESP 22)
        var rabiSodic = PythonAiClient.BuildFallbackPrediction(new AnalyzeSoilRequest
        {
            Nitrogen = 20, Phosphorus = 10, Potassium = 60,
            Temperature = 15, Humidity = 50, Ph = 9.0, Rainfall = 20, Ec = 1.5,
            OrganicCarbon = 0.5, SoilTexture = "Loamy", Season = "Rabi",
            Sar = 20, EspPct = 22, CecCmolKg = 10
        });
        var rabiNames = rabiSodic.TopCrops.Select(c => c.Crop).ToList();
        Assert.That(rabiNames, Does.Not.Contain("chickpea"));
        Assert.That(rabiNames, Does.Not.Contain("lentil"));
        Assert.That(rabiNames, Does.Contain("barley"));

        // 2. Nutrient-deficiency cap: Low Zn or Low K never labelled "Optimal"
        var lowZn = PythonAiClient.BuildFallbackPrediction(new AnalyzeSoilRequest
        {
            Nitrogen = 75, Phosphorus = 100, Potassium = 60,
            Temperature = 32, Humidity = 65, Ph = 7.4, Rainfall = 150, Ec = 1.0,
            OrganicCarbon = 0.85, SoilTexture = "Clay", Season = "Kharif",
            Sar = 2, EspPct = 2, ZincMgKg = 0.35
        });
        Assert.That(lowZn.FertilityClass, Is.Not.EqualTo("Optimal"));

        // 3. Calibrated human-review flag: mild acidity (pH 5.4) does not spam human review
        var mildAcidDiag = ScientificAgronomyEngine.ClassifySoilConstraints(new AnalyzeSoilRequest
        {
            Nitrogen = 60, Phosphorus = 40, Potassium = 60,
            Temperature = 22, Humidity = 65, Ph = 5.4, Rainfall = 150, Ec = 0.3,
            OrganicCarbon = 2.0, SoilTexture = "Loamy", Season = "Kharif", Sar = 1, EspPct = 1
        });
        Assert.That(mildAcidDiag.HumanReviewRequired, Is.False);

        // 4. Particle-size texture sum plausibility check (Sand+Silt+Clay = 240% blocked)
        var badTexDiag = ScientificAgronomyEngine.ClassifySoilConstraints(new AnalyzeSoilRequest
        {
            Nitrogen = 60, Phosphorus = 40, Potassium = 60,
            Temperature = 22, Humidity = 65, Ph = 7.2, Rainfall = 100, Ec = 1.0,
            OrganicCarbon = 0.8, SandPct = 80, SiltPct = 80, ClayPct = 80
        });
        Assert.That(badTexDiag.HumanReviewRequired, Is.True);
        Assert.That(badTexDiag.Payload["plausibility_blocked"], Is.EqualTo(true));

        // 5. OC mineralization N credit differentiates Urea between low-OC and high-OC soils
        var reqLowOc = new AnalyzeSoilRequest { Nitrogen = 60, Phosphorus = 40, Potassium = 60, Temperature = 25, Humidity = 60, Ph = 7.5, Rainfall = 100, Ec = 0.8, OrganicCarbon = 0.35 };
        var reqHighOc = new AnalyzeSoilRequest { Nitrogen = 60, Phosphorus = 40, Potassium = 60, Temperature = 25, Humidity = 60, Ph = 7.5, Rainfall = 100, Ec = 0.8, OrganicCarbon = 2.20 };
        var rxLow = ScientificAgronomyEngine.CalculatePrescription(reqLowOc, "maize", ScientificAgronomyEngine.ClassifySoilConstraints(reqLowOc));
        var rxHigh = ScientificAgronomyEngine.CalculatePrescription(reqHighOc, "maize", ScientificAgronomyEngine.ClassifySoilConstraints(reqHighOc));
        Assert.That(rxLow.UreaKgHa, Is.GreaterThan(rxHigh.UreaKgHa));
    }

    [Test]
    public void V2Phase1_ScientificIntelligence_MirroredIdenticallyInDotNetEngine()
    {
        // 1. 3-Stage Crop Engine + Explicit Exclusion Reasons (Salinity + Shallow Depth + AEZ)
        var salPred = PythonAiClient.BuildFallbackPrediction(new AnalyzeSoilRequest
        {
            Region = "Punjab, Pakistan", Nitrogen = 60, Phosphorus = 40, Potassium = 60,
            Temperature = 16, Humidity = 55, Ph = 8.1, Rainfall = 30, Ec = 12.0,
            OrganicCarbon = 0.7, SoilTexture = "Loamy", Season = "Rabi", Sar = 6, EspPct = 7
        });
        var salJson = System.Text.Json.JsonSerializer.Serialize(salPred.SoilConstraints);
        Assert.That(salJson, Does.Contain(EcoCropSqiEngine.CropKbVersion));
        Assert.That(salJson, Does.Contain("excluded_crops"));
        Assert.That(salJson, Does.Contain("chickpea"));
        Assert.That(salPred.TopCrops[0].PrimaryLimitingFactor, Is.Not.Null.And.Not.Empty);
        Assert.That(salPred.TopCrops[0].AbsoluteSuitabilityPct, Is.Not.Null.And.InRange(1.0, 100.0));
        Assert.That(salPred.TopCrops[0].TieBand, Is.Not.Null.And.Not.Empty);

        // Normal Rabi loam must include Wheat in Top-3 & hot arid Kharif must surface Pakistan arid crops (sorghum/millet/guar)
        var rabiNorm = PythonAiClient.BuildFallbackPrediction(new AnalyzeSoilRequest
        {
            Region = "Faisalabad, Punjab, Pakistan", Nitrogen = 65, Phosphorus = 38, Potassium = 60,
            Temperature = 16, Humidity = 55, Ph = 7.2, Rainfall = 25, Ec = 0.9,
            OrganicCarbon = 0.85, SoilTexture = "Loamy", Season = "Rabi", Sar = 2, EspPct = 2
        });
        Assert.That(rabiNorm.TopCrops.Select(c => c.Crop), Does.Contain("wheat"));

        var aridKharif = PythonAiClient.BuildFallbackPrediction(new AnalyzeSoilRequest
        {
            Region = "Bahawalpur, Punjab, Pakistan", Nitrogen = 28, Phosphorus = 18, Potassium = 45,
            Temperature = 39, Humidity = 32, Ph = 8.1, Rainfall = 14, Ec = 4.2,
            OrganicCarbon = 0.25, SoilTexture = "Sandy", Season = "Kharif", Sar = 4, EspPct = 4.5
        });
        Assert.That(aridKharif.TopCrops.Select(c => c.Crop).Any(c => c is "guar" or "millet" or "sorghum"), Is.True);

        var shallowPred = PythonAiClient.BuildFallbackPrediction(new AnalyzeSoilRequest
        {
            Region = "Punjab, Pakistan", Nitrogen = 60, Phosphorus = 40, Potassium = 60,
            Temperature = 30, Humidity = 65, Ph = 7.4, Rainfall = 90, Ec = 0.9,
            OrganicCarbon = 0.8, SoilTexture = "Loamy", Season = "Kharif", SoilDepthCm = 8.0, Sar = 2, EspPct = 2
        });
        var shallowJson = System.Text.Json.JsonSerializer.Serialize(shallowPred.SoilConstraints);
        Assert.That(shallowJson, Does.Contain("Rooting Depth"));
        Assert.That(shallowJson, Does.Contain("Hydro-Climatic AEZ"));

        // 2. Formal 6-state diagnostic_state & uncertainty_profile
        var normDiag = ScientificAgronomyEngine.ClassifySoilConstraints(new AnalyzeSoilRequest
        {
            Region = "Punjab, Pakistan", Nitrogen = 85, Phosphorus = 45, Potassium = 75,
            Temperature = 22, Humidity = 60, Ph = 7.0, Rainfall = 100, Ec = 0.8,
            OrganicCarbon = 1.1, Sar = 2, EspPct = 2
        });
        Assert.That(normDiag.Payload["diagnostic_state"], Is.EqualTo("NORMAL"));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(normDiag.Payload["uncertainty_profile"]), Does.Contain("64.9%"));

        var peatDiag = ScientificAgronomyEngine.ClassifySoilConstraints(new AnalyzeSoilRequest
        {
            Nitrogen = 60, Phosphorus = 40, Potassium = 60, Temperature = 16, Humidity = 70,
            Ph = 4.4, Rainfall = 150, Ec = 0.4, OrganicCarbon = 18.0, Sar = 1, EspPct = 1
        });
        Assert.That(peatDiag.Payload["diagnostic_state"], Is.EqualTo("OUT_OF_DOMAIN"));

        // 3. Measured Fe/B amendments + Formula Transparency
        var microReq = new AnalyzeSoilRequest
        {
            Nitrogen = 40, Phosphorus = 15, Potassium = 30, Temperature = 18, Humidity = 55,
            Ph = 8.2, Rainfall = 35, Ec = 1.1, OrganicCarbon = 0.6, CaCo3Pct = 14.0,
            IronMgKg = 2.6, BoronMgKg = 0.30, SoilTexture = "Loamy", Season = "Rabi"
        };
        var microRx = ScientificAgronomyEngine.CalculatePrescription(microReq, "wheat", ScientificAgronomyEngine.ClassifySoilConstraints(microReq));
        var microJson = System.Text.Json.JsonSerializer.Serialize(microRx.FullPrescriptionObject);
        Assert.That(microJson, Does.Contain("AMEND-FE-NFDC"));
        Assert.That(microJson, Does.Contain("AMEND-B-NFDC"));
        Assert.That(microJson, Does.Contain("formula_transparency"));
        Assert.That(microJson, Does.Contain("Ca-phosphate fixation"));
    }

    [Test]
    public void IrrigationWaterQuality_FAO29_WAPDA_AndSalinityYieldCeiling_VerifiedInDotNet()
    {
        // 1. FAO-29 & WAPDA Hazardous Tubewell Water (ECw=3.2 dS/m, SARw=12.0, RSC=3.0 meq/L)
        var tubewellReq = new AnalyzeSoilRequest
        {
            Nitrogen = 55, Phosphorus = 28, Potassium = 60, Temperature = 33, Humidity = 52,
            Ph = 8.0, Rainfall = 45, Ec = 1.2, OrganicCarbon = 0.65, SoilTexture = "Loamy",
            Season = "Kharif", Region = "Multan, Punjab, Pakistan", Sar = 4, EspPct = 4.5, CecCmolKg = 12,
            IrrigationSource = "tubewell", WaterEcDsM = 3.2, WaterSar = 12.0, WaterRscMeqL = 3.0
        };
        var twDiag = ScientificAgronomyEngine.ClassifySoilConstraints(tubewellReq);
        var twRx = ScientificAgronomyEngine.CalculatePrescription(tubewellReq, "cotton", twDiag);
        var twJson = System.Text.Json.JsonSerializer.Serialize(twDiag.Constraints);
        Assert.That(twJson, Does.Contain("FAO29-ECW-02"));
        Assert.That(twJson, Does.Contain("FAO29-SARW-02"));
        Assert.That(twJson, Does.Contain("WAPDA-RSC-02"));
        Assert.That(twDiag.HumanReviewRequired, Is.True);
        var twAmendJson = System.Text.Json.JsonSerializer.Serialize(twRx.Amendments);
        Assert.That(twAmendJson, Does.Contain("AMEND-GYPSUM-WATER"));
        Assert.That(twAmendJson, Does.Contain("0.75"));

        // 2. Canal irrigation suppresses rainfed FAO-MOIST-LIMITED while Rainfed keeps it
        var rainfedReq = new AnalyzeSoilRequest
        {
            Nitrogen = 55, Phosphorus = 30, Potassium = 55, Temperature = 35, Humidity = 42,
            Ph = 8.0, Rainfall = 18, Ec = 1.1, OrganicCarbon = 0.45, SoilTexture = "Sandy",
            Season = "Kharif", Region = "Bahawalpur, Punjab, Pakistan", Sar = 3, EspPct = 3,
            IrrigationSource = "rainfed"
        };
        var canalReq = new AnalyzeSoilRequest
        {
            Nitrogen = 55, Phosphorus = 30, Potassium = 55, Temperature = 35, Humidity = 42,
            Ph = 8.0, Rainfall = 18, Ec = 1.1, OrganicCarbon = 0.45, SoilTexture = "Sandy",
            Season = "Kharif", Region = "Bahawalpur, Punjab, Pakistan", Sar = 3, EspPct = 3,
            IrrigationSource = "canal"
        };
        Assert.That(System.Text.Json.JsonSerializer.Serialize(ScientificAgronomyEngine.ClassifySoilConstraints(rainfedReq).Constraints), Does.Contain("FAO-MOIST-LIMITED"));
        Assert.That(System.Text.Json.JsonSerializer.Serialize(ScientificAgronomyEngine.ClassifySoilConstraints(canalReq).Constraints), Does.Not.Contain("FAO-MOIST-LIMITED"));

        // 3. Liebig Salinity & Sodicity Yield Ceiling across high EC (9.0 & 12.0 dS/m)
        foreach (double ec in new[] { 6.0, 9.0, 12.0 })
        {
            var salReq = new AnalyzeSoilRequest
            {
                Nitrogen = 60, Phosphorus = 40, Potassium = 60, Temperature = 32, Humidity = 55,
                Ph = 8.1, Rainfall = 60, Ec = ec, OrganicCarbon = 0.65, SoilTexture = "Loamy",
                Season = "Kharif", Region = "Punjab, Pakistan", Sar = 6, EspPct = 8
            };
            var pred = PythonAiClient.BuildFallbackPrediction(salReq);
            foreach (var c in pred.TopCrops)
            {
                double mhPct = c.SuitabilityFactors!["maas_hoffman_salinity_yield"] * 100.0;
                double sodPct = c.SuitabilityFactors!["sodicity_esp_fit"] * 100.0;
                Assert.That(c.AbsoluteSuitabilityPct!.Value, Is.LessThanOrEqualTo(mhPct + 0.15));
                Assert.That(c.AbsoluteSuitabilityPct!.Value, Is.LessThanOrEqualTo(sodPct + 0.15));
            }
        }
    }

    [Test]
    public void DifferentialParity_500RandomSoils_PythonAndDotNetEnginesMatchWithin1Pct()
    {
        var fixturePath = Path.GetFullPath(Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", "..", "differential_500_soils_fixture.json"));
        Assert.That(File.Exists(fixturePath), Is.True, $"Differential fixture missing: {fixturePath}");

        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(fixturePath));
        int total = 0;
        int stateMismatches = 0;
        int classMismatches = 0;
        int doseMismatches = 0;
        int sqiMismatches = 0;
        var sampleDiffs = new List<string>();

        foreach (var row in doc.RootElement.EnumerateArray())
        {
            total++;
            var inp = row.GetProperty("input");
            var req = new AnalyzeSoilRequest
            {
                Nitrogen = inp.GetProperty("Nitrogen").GetDouble(),
                Phosphorus = inp.GetProperty("Phosphorus").GetDouble(),
                Potassium = inp.GetProperty("Potassium").GetDouble(),
                Temperature = inp.GetProperty("Temperature").GetDouble(),
                Humidity = inp.GetProperty("Humidity").GetDouble(),
                Ph = inp.GetProperty("Ph").GetDouble(),
                Rainfall = inp.GetProperty("Rainfall").GetDouble(),
                Ec = inp.GetProperty("Ec").GetDouble(),
                OrganicCarbon = inp.GetProperty("OrganicCarbon").GetDouble(),
                SoilTexture = inp.GetProperty("SoilTexture").GetString() ?? "Loamy",
                Season = inp.GetProperty("Season").GetString() ?? "Kharif",
                Region = inp.GetProperty("Region").GetString(),
                Sar = inp.GetProperty("Sar").ValueKind == System.Text.Json.JsonValueKind.Number ? inp.GetProperty("Sar").GetDouble() : null,
                EspPct = inp.GetProperty("EspPct").ValueKind == System.Text.Json.JsonValueKind.Number ? inp.GetProperty("EspPct").GetDouble() : null,
                CecCmolKg = inp.GetProperty("CecCmolKg").ValueKind == System.Text.Json.JsonValueKind.Number ? inp.GetProperty("CecCmolKg").GetDouble() : null,
                ZincMgKg = inp.GetProperty("ZincMgKg").ValueKind == System.Text.Json.JsonValueKind.Number ? inp.GetProperty("ZincMgKg").GetDouble() : null,
                IronMgKg = inp.GetProperty("IronMgKg").ValueKind == System.Text.Json.JsonValueKind.Number ? inp.GetProperty("IronMgKg").GetDouble() : null,
                BoronMgKg = inp.GetProperty("BoronMgKg").ValueKind == System.Text.Json.JsonValueKind.Number ? inp.GetProperty("BoronMgKg").GetDouble() : null,
                SoilDepthCm = inp.GetProperty("SoilDepthCm").GetDouble(),
                BulkDensityGCm3 = inp.GetProperty("BulkDensityGCm3").GetDouble()
            };
            var targetCrop = inp.GetProperty("TargetCrop").GetString() ?? "wheat";

            var diag = ScientificAgronomyEngine.ClassifySoilConstraints(req);
            var rx = ScientificAgronomyEngine.CalculatePrescription(req, targetCrop, diag, includeTracePayload: false);
            var csState = diag.Payload["diagnostic_state"]?.ToString();
            var (csSqi, _, _) = EcoCropSqiEngine.ComputeSoilQualityIndex(req, csState);

            var pyState = row.GetProperty("py_diag_state").GetString();
            if (pyState != csState)
            {
                stateMismatches++;
                if (sampleDiffs.Count < 8) sampleDiffs.Add($"#{total} state py={pyState} vs cs={csState} (pH={req.Ph}, EC={req.Ec}, OC={req.OrganicCarbon})");
            }

            var pyClass = row.GetProperty("py_primary_class").GetString();
            if (pyClass != diag.PrimaryConstraintClass)
            {
                classMismatches++;
                if (sampleDiffs.Count < 8) sampleDiffs.Add($"#{total} class py={pyClass} vs cs={diag.PrimaryConstraintClass}");
            }

            double pySqi = row.GetProperty("py_sqi").GetDouble();
            if (Math.Abs(pySqi - csSqi) > 0.15)
            {
                sqiMismatches++;
                if (sampleDiffs.Count < 8) sampleDiffs.Add($"#{total} sqi py={pySqi} vs cs={csSqi}");
            }

            double pyUrea = row.GetProperty("py_urea").GetDouble();
            double pyDap = row.GetProperty("py_dap").GetDouble();
            double pyMop = row.GetProperty("py_mop").GetDouble();
            if (Math.Abs(pyUrea - rx.UreaKgHa) > Math.Max(0.2, pyUrea * 0.01)
                || Math.Abs(pyDap - rx.DapKgHa) > Math.Max(0.2, pyDap * 0.01)
                || Math.Abs(pyMop - rx.MopKgHa) > Math.Max(0.2, pyMop * 0.01))
            {
                doseMismatches++;
                if (sampleDiffs.Count < 8) sampleDiffs.Add($"#{total} dose ({targetCrop}) py=({pyUrea},{pyDap},{pyMop}) vs cs=({rx.UreaKgHa},{rx.DapKgHa},{rx.MopKgHa})");
            }
        }

        TestContext.Out.WriteLine($"Differential Parity ({total} random soils): stateMismatches={stateMismatches}, classMismatches={classMismatches}, sqiMismatches={sqiMismatches}, doseMismatches={doseMismatches}");
        Assert.That(total, Is.EqualTo(500));
        Assert.That(stateMismatches, Is.EqualTo(0), string.Join(" | ", sampleDiffs));
        Assert.That(classMismatches, Is.EqualTo(0), string.Join(" | ", sampleDiffs));
        Assert.That(sqiMismatches, Is.EqualTo(0), string.Join(" | ", sampleDiffs));
        Assert.That(doseMismatches, Is.EqualTo(0), string.Join(" | ", sampleDiffs));
    }

    [Test]
    public void Dim3_CecBufferedLime_StagedGypsum_BoronToxicity_And_FrostHardiness_MatchPythonRules()
    {
        // 1. CEC-buffered lime monotonicity: pH 5.4 (mild) < pH 4.5 Loam CEC 14 < pH 4.5 Clay CEC 28
        var s16 = new AnalyzeSoilRequest { Nitrogen = 60, Phosphorus = 40, Potassium = 60, Ph = 5.4, Ec = 0.5, OrganicCarbon = 1.0, Temperature = 24, Humidity = 60, Rainfall = 100, SoilTexture = "Loamy", Season = "Kharif", CecCmolKg = 12 };
        var s17 = new AnalyzeSoilRequest { Nitrogen = 60, Phosphorus = 40, Potassium = 60, Ph = 4.5, Ec = 0.5, OrganicCarbon = 1.0, Temperature = 24, Humidity = 60, Rainfall = 100, SoilTexture = "Loamy", Season = "Kharif", CecCmolKg = 14 };
        var s18 = new AnalyzeSoilRequest { Nitrogen = 60, Phosphorus = 40, Potassium = 60, Ph = 4.5, Ec = 0.5, OrganicCarbon = 1.0, Temperature = 24, Humidity = 60, Rainfall = 100, SoilTexture = "Clay", Season = "Kharif", CecCmolKg = 28 };
        var rx16 = ScientificAgronomyEngine.CalculatePrescription(s16, "maize", ScientificAgronomyEngine.ClassifySoilConstraints(s16));
        var rx17 = ScientificAgronomyEngine.CalculatePrescription(s17, "maize", ScientificAgronomyEngine.ClassifySoilConstraints(s17));
        var rx18 = ScientificAgronomyEngine.CalculatePrescription(s18, "maize", ScientificAgronomyEngine.ClassifySoilConstraints(s18));
        double l16 = System.Text.Json.JsonSerializer.SerializeToElement(rx16.Amendments).EnumerateArray().First(a => a.GetProperty("rule_id").GetString() == "AMEND-LIME-ACID").GetProperty("quantity_kg_ha").GetDouble();
        double l17 = System.Text.Json.JsonSerializer.SerializeToElement(rx17.Amendments).EnumerateArray().First(a => a.GetProperty("rule_id").GetString() == "AMEND-LIME-ACID").GetProperty("quantity_kg_ha").GetDouble();
        double l18 = System.Text.Json.JsonSerializer.SerializeToElement(rx18.Amendments).EnumerateArray().First(a => a.GetProperty("rule_id").GetString() == "AMEND-LIME-ACID").GetProperty("quantity_kg_ha").GetDouble();
        Assert.That(l16, Is.LessThan(l17));
        Assert.That(l17, Is.LessThan(l18));

        // 2. Staged gypsum for extreme ESP 40 (8.71 t/ha pure / 11.61 t/ha @75%)
        var s14 = new AnalyzeSoilRequest { Nitrogen = 40, Phosphorus = 20, Potassium = 50, Ph = 9.3, Ec = 1.5, OrganicCarbon = 0.5, Temperature = 16, Humidity = 50, Rainfall = 20, SoilTexture = "Loamy", Season = "Rabi", Sar = 46, EspPct = 40, CecCmolKg = 15, SoilDepthCm = 15, BulkDensityGCm3 = 1.5 };
        var d14 = ScientificAgronomyEngine.ClassifySoilConstraints(s14);
        var rx14 = ScientificAgronomyEngine.CalculatePrescription(s14, "wheat", d14);
        var g14 = System.Text.Json.JsonSerializer.SerializeToElement(rx14.Amendments).EnumerateArray().First(a => a.GetProperty("rule_id").GetString() == "AMEND-GYPSUM-SODIC");
        Assert.That(g14.GetProperty("pure_gypsum_t_ha").GetDouble(), Is.EqualTo(8.71).Within(0.05));
        Assert.That(g14.GetProperty("staged_application_required").GetBoolean(), Is.True);

        // 3. Boron toxicity (B=3.8 mg/kg, R8): human review required, AMEND-B-LEACH emitted, pulses excluded
        var sR8 = new AnalyzeSoilRequest { Nitrogen = 60, Phosphorus = 35, Potassium = 60, Ph = 7.4, Ec = 1.1, OrganicCarbon = 0.75, Temperature = 16, Humidity = 55, Rainfall = 30, SoilTexture = "Loamy", Season = "Rabi", Region = "Punjab, Pakistan", Sar = 3, EspPct = 3, BoronMgKg = 3.8 };
        var dR8 = ScientificAgronomyEngine.ClassifySoilConstraints(sR8);
        var rxR8 = ScientificAgronomyEngine.CalculatePrescription(sR8, "wheat", dR8);
        var cropsR8 = EcoCropSqiEngine.EvaluateEcoCropTop3(sR8, isProvisional: false).Select(c => c.Crop).ToList();
        Assert.That(dR8.HumanReviewRequired, Is.True);
        Assert.That(System.Text.Json.JsonSerializer.SerializeToElement(rxR8.Amendments).EnumerateArray().Any(a => a.GetProperty("rule_id").GetString() == "AMEND-B-LEACH"), Is.True);
        Assert.That(cropsR8, Does.Not.Contain("chickpea"));
        Assert.That(cropsR8, Does.Not.Contain("lentil"));

        // 4. Frost Rabi (2.0 C, R6): frost-sensitive pulses excluded; barley & wheat lead
        var sR6 = new AnalyzeSoilRequest { Nitrogen = 60, Phosphorus = 35, Potassium = 60, Ph = 7.5, Ec = 0.8, OrganicCarbon = 0.8, Temperature = 2.0, Humidity = 60, Rainfall = 40, SoilTexture = "Loamy", Season = "Rabi", Region = "Punjab, Pakistan", Sar = 2, EspPct = 2 };
        var cropsR6 = EcoCropSqiEngine.EvaluateEcoCropTop3(sR6, isProvisional: false).Select(c => c.Crop).ToList();
        Assert.That(cropsR6, Does.Not.Contain("lentil"));
        Assert.That(cropsR6, Does.Not.Contain("chickpea"));
        Assert.That(cropsR6[0], Is.EqualTo("barley"));
    }

    [Test]
    public void BucketB_SqiConsistencyCap_And_Fao29LeachingSaltDrift_MatchPythonExactly()
    {
        // 1. SQI-to-SEVERE consistency cap (Southern Sweden pH 4.5 -> SQI capped at 49.0)
        var sweReq = new AnalyzeSoilRequest
        {
            Region = "Southern Sweden", Nitrogen = 90, Phosphorus = 18, Potassium = 100,
            Ph = 4.5, Ec = 0.2, OrganicCarbon = 3.0, Temperature = 11, Humidity = 75,
            Rainfall = 700, SoilTexture = "Sandy", Season = "Rabi", IrrigationSource = "rainfed",
            Sar = 1, EspPct = 1, CecCmolKg = 12
        };
        var swePred = PythonAiClient.BuildFallbackPrediction(sweReq);
        Assert.That(swePred.SoilConstraints!["diagnostic_state"]?.ToString(), Is.EqualTo("SEVERE"));
        Assert.That(swePred.SoilHealthScore, Is.LessThanOrEqualTo(49.0));
        var sqiEl = System.Text.Json.JsonSerializer.SerializeToElement(swePred.SoilConstraints["sqi_breakdown"]);
        Assert.That(sqiEl.GetProperty("severity_cap_applied").GetBoolean(), Is.True);

        // 2. FAO-29 Leaching Requirement & 3-season ECe drift exact hand-check (ECw=3.0 on Clay, RSC=3.25)
        var wqReq = new AnalyzeSoilRequest
        {
            Nitrogen = 55, Phosphorus = 28, Potassium = 60, Ph = 8.0, Ec = 1.2, OrganicCarbon = 0.65,
            Temperature = 33, Humidity = 50, Rainfall = 60, SoilTexture = "Clay", Season = "Kharif",
            IrrigationSource = "tubewell", WaterEcDsM = 3.0, WaterSar = 12.0, WaterRscMeqL = 3.25
        };
        var wqDiag = ScientificAgronomyEngine.ClassifySoilConstraints(wqReq);
        var wqEl = System.Text.Json.JsonSerializer.SerializeToElement(wqDiag.Payload["irrigation_water_quality"]);
        Assert.That(wqEl.GetProperty("leaching_requirement_moderate_crop_pct").GetDouble(), Is.EqualTo(25.0).Within(0.1));
        Assert.That(wqEl.GetProperty("leaching_requirement_tolerant_crop_pct").GetDouble(), Is.EqualTo(11.1).Within(0.1));
        Assert.That(wqEl.GetProperty("extra_leaching_water_pct").GetDouble(), Is.EqualTo(33.3).Within(0.2));
        Assert.That(wqEl.GetProperty("projected_root_zone_ece_ds_m").GetDouble(), Is.EqualTo(6.30).Within(0.02));
        Assert.That(wqEl.GetProperty("projected_ece_season_3_ds_m").GetDouble(), Is.GreaterThan(wqEl.GetProperty("projected_ece_season_1_ds_m").GetDouble()));
        Assert.That(wqEl.GetProperty("water_gypsum_kg_per_1000m3").GetDouble(), Is.EqualTo(172.2).Within(0.2));
        Assert.That(wqEl.GetProperty("three_season_accumulation_risk").GetString(), Is.EqualTo("Critical"));

        // 3. Global 40-Crop FAO EcoCrop parity checks (Sweden Rye/Oats/Potato, Saudi Date Palm, Saskatchewan Spring Cereals, Nigeria Cassava)
        var sweTop = swePred.TopCrops.Select(c => c.Crop).ToHashSet();
        Assert.That(sweTop.Overlaps(new[] { "rye", "oats", "potato" }), Is.True, $"Expected acid-tolerant Nordic crop, got: {string.Join(", ", sweTop)}");

        var saudiReq = new AnalyzeSoilRequest
        {
            Region = "Al-Qassim, Saudi Arabia", Nitrogen = 80, Phosphorus = 20, Potassium = 180,
            Ph = 8.2, Ec = 3.5, OrganicCarbon = 0.4, Temperature = 39, Humidity = 20,
            Rainfall = 45, SoilTexture = "Sandy", Season = "Perennial", IrrigationSource = "drip",
            Sar = 8, EspPct = 9, CecCmolKg = 9, WaterEcDsM = 2.5
        };
        Assert.That(EcoCropSqiEngine.EvaluateEcoCropTop3(saudiReq, false).Select(c => c.Crop), Does.Contain("date_palm"));

        var saskReq = new AnalyzeSoilRequest
        {
            Region = "Saskatchewan, Canada", Nitrogen = 110, Phosphorus = 25, Potassium = 160,
            Ph = 7.4, Ec = 0.6, OrganicCarbon = 2.2, Temperature = 13, Humidity = 55,
            Rainfall = 400, SoilTexture = "Loamy", Season = "Kharif", IrrigationSource = "rainfed",
            Sar = 2, EspPct = 3, CecCmolKg = 23
        };
        var saskTop = EcoCropSqiEngine.EvaluateEcoCropTop3(saskReq, false).Select(c => c.Crop).ToHashSet();
        Assert.That(saskTop.Overlaps(new[] { "wheat", "canola", "barley" }), Is.True, $"Expected temperate spring cereal, got: {string.Join(", ", saskTop)}");
        Assert.That(saskTop, Does.Not.Contain("maize"));
    }

    [Test]
    public void V32_Batch2Defects_And45CropGlobalParity_MatchPythonRules()
    {
        // C1 + M4: Kerala tropical Perennial -> tropical plantations lead, apple excluded
        var keralaReq = new AnalyzeSoilRequest
        {
            Region = "Kerala, India", Nitrogen = 160, Phosphorus = 50, Potassium = 200,
            Ph = 5.5, Ec = 0.4, OrganicCarbon = 3.8, Temperature = 28, Humidity = 88, Rainfall = 300,
            SoilTexture = "Clay", Season = "Perennial", IrrigationSource = "rainfed", Sar = 2, EspPct = 3, CecCmolKg = 32
        };
        var keralaCrops = EcoCropSqiEngine.EvaluateEcoCropTop3(keralaReq, false).Select(c => c.Crop).ToList();
        Assert.That(keralaCrops, Does.Not.Contain("apple"));
        Assert.That(keralaCrops.Any(c => c is "tea" or "pineapple" or "oil_palm" or "rubber" or "coconut" or "banana"), Is.True);

        // C2 + N1: Strict monotonicity (#1 >= #2 >= #3) + unified sodicity keys
        var multanReq = new AnalyzeSoilRequest
        {
            Region = "Multan, Punjab, Pakistan", Nitrogen = 90, Phosphorus = 22, Potassium = 110,
            Ph = 8.4, Ec = 4.5, OrganicCarbon = 0.40, Temperature = 39, Humidity = 30, Rainfall = 20,
            SoilTexture = "Sandy", Season = "Kharif", IrrigationSource = "tubewell",
            Sar = 16, EspPct = 19, CecCmolKg = 10, WaterEcDsM = 3.0, WaterRscMeqL = 5.0
        };
        var multanTop = EcoCropSqiEngine.EvaluateEcoCropTop3(multanReq, true);
        for (int i = 0; i < multanTop.Count - 1; i++)
            Assert.That(multanTop[i].AbsoluteSuitabilityPct ?? 0.0, Is.GreaterThanOrEqualTo(multanTop[i + 1].AbsoluteSuitabilityPct ?? 0.0));
        Assert.That(multanTop[0].SuitabilityFactors!.ContainsKey("sodicity_esp_fit"), Is.True);
        Assert.That(multanTop[0].SuitabilityFactors!.ContainsKey("sodicity_tolerance"), Is.True);

        // C3: Starvation + arid rainfed Balochistan must NOT score >= 70% Suitable
        var balochReq = new AnalyzeSoilRequest
        {
            Region = "Balochistan, Pakistan", Nitrogen = 8, Phosphorus = 2, Potassium = 5,
            Ph = 7.8, Ec = 0.5, OrganicCarbon = 0.15, Temperature = 30, Humidity = 20, Rainfall = 10,
            SoilTexture = "Sandy", Season = "Kharif", IrrigationSource = "rainfed", Sar = 3, EspPct = 4, CecCmolKg = 5
        };
        var balochTop = EcoCropSqiEngine.EvaluateEcoCropTop3(balochReq, false);
        Assert.That(balochTop[0].AbsoluteSuitabilityPct, Is.LessThan(70.0));
        Assert.That(balochTop[0].SuitabilityTier, Is.Not.EqualTo("Suitable"));

        // M2: Mutually-confirmed extreme alkali (SAR 35, ESP 45) computes staged gypsum, NOT hold
        var haryanaReq = new AnalyzeSoilRequest
        {
            Region = "Haryana, India", Nitrogen = 85, Phosphorus = 20, Potassium = 100,
            Ph = 10.2, Ec = 3.0, OrganicCarbon = 0.30, Temperature = 34, Humidity = 40, Rainfall = 40,
            SoilTexture = "Clay", Season = "Kharif", IrrigationSource = "tubewell",
            Sar = 35, EspPct = 45, CecCmolKg = 35, WaterEcDsM = 1.5, WaterRscMeqL = 8.0
        };
        var haryanaDiag = ScientificAgronomyEngine.ClassifySoilConstraints(haryanaReq);
        var haryanaRx = ScientificAgronomyEngine.CalculatePrescription(haryanaReq, "cotton", haryanaDiag);
        var haryanaAmendIds = System.Text.Json.JsonSerializer.SerializeToElement(haryanaRx.Amendments)
            .EnumerateArray().Select(a => a.GetProperty("rule_id").GetString()).ToList();
        Assert.That(haryanaAmendIds, Does.Contain("AMEND-GYPSUM-SODIC"));
        Assert.That(haryanaAmendIds, Does.Not.Contain("AMEND-GYPSUM-HOLD"));

        // M3: Lethal heat 48 C (Riyadh) -> OUT_OF_DOMAIN, SQI < 39, PROVISIONAL, INSUFFICIENT_ELIGIBLE_CROPS
        var riyadhReq = new AnalyzeSoilRequest
        {
            Region = "Riyadh, Saudi Arabia", Nitrogen = 100, Phosphorus = 25, Potassium = 120,
            Ph = 8.1, Ec = 1.5, OrganicCarbon = 0.4, Temperature = 48, Humidity = 12, Rainfall = 2,
            SoilTexture = "Sandy", Season = "Kharif", IrrigationSource = "drip", Sar = 4, EspPct = 5, CecCmolKg = 9
        };
        var riyadhPred = PythonAiClient.BuildFallbackPrediction(riyadhReq);
        Assert.That(riyadhPred.SoilConstraints!["diagnostic_state"]?.ToString(), Is.EqualTo("OUT_OF_DOMAIN"));
        Assert.That(riyadhPred.SoilHealthScore, Is.LessThan(39.0));
        Assert.That(riyadhPred.RecommendationStatus, Is.EqualTo("PROVISIONAL_REQUIRES_EXPERT_VERIFICATION"));
        var cesEl = System.Text.Json.JsonSerializer.SerializeToElement(riyadhPred.SoilConstraints["crop_evaluation_summary"]);
        Assert.That(cesEl.GetProperty("eligibility_status").GetString(), Is.EqualTo("INSUFFICIENT_ELIGIBLE_CROPS"));
    }
}
