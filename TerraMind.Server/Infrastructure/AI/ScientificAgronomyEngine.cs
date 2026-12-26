using TerraMind.Server.Application.DTOs;

namespace TerraMind.Server.Infrastructure.AI;

/// <summary>
/// TerraMind.AgronomyEngine (v2.0.0) — Deterministic, traceable soil science & farm economics engine.
/// Mirrors TerraMind.AI/app/services/agronomy_rules_engine.py so both online FastAPI and standalone
/// ASP.NET Core paths enforce identical USDA Handbook 60 / FAO / NFDC-PARC scientific invariants.
/// </summary>
public static class ScientificAgronomyEngine
{
    public const string RuleEngineVersion = "TM-AGRO-2.0.0";
    public const string PriceTableVersion = "NFDC-PARC-Punjab-Ref-2026Q1";
    public const string PriceTableDisclaimer =
        "Reference benchmark prices (NFDC/PARC & Punjab Crop Reporting Service 2025-2026); " +
        "NOT a live mandi feed. Verify against local district market rates before procurement.";
    public const double UsdToPkr = 278.5;
    private static readonly string[] SaTokens = ["pakistan", "punjab", "sindh", "kpk", "balochistan", "multan", "faisalabad", "lahore", "mardan", "badin", "chakwal", "gujranwala", "bahawalpur", "swat", "sargodha", "gujrat", "india", "bangladesh", "nepal", "south asia"];
    private static readonly string[] UsEuTokens = ["usa", "united states", "iowa", "california", "texas", "kansas", "canada", "saskatchewan", "europe", "germany", "france", "sweden", "ukraine", "uk", "netherlands", "spain"];

    private sealed record CropBench(
        double NReq, double P2O5Req, double K2OReq,
        double PhMin, double PhMax, double EcMax,
        double YieldTHa, double PriceUsdT,
        double SeedUsdHa, double IrrigUsdHa, double LabourMachUsdHa, double PrepTransUsdHa);

    private static readonly Dictionary<string, CropBench> Benchmarks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["rice"]        = new(120, 60, 60, 5.5, 7.5, 3.0, 4.4, 340, 52, 185, 265, 95),
        ["maize"]       = new(135, 65, 55, 5.8, 7.5, 1.8, 6.2, 225, 78, 120, 215, 85),
        ["wheat"]       = new(120, 60, 40, 6.0, 8.2, 6.0, 3.8, 285, 60, 105, 190, 75),
        ["barley"]      = new(90,  45, 35, 6.0, 8.5, 8.0, 3.4, 245, 48, 75,  165, 65),
        ["mustard"]     = new(85,  45, 35, 6.0, 8.2, 4.5, 1.6, 680, 32, 65,  145, 55),
        ["sugarcane"]   = new(175, 85, 95, 5.8, 8.0, 1.7, 72.0, 38, 240, 295, 420, 260),
        ["cotton"]      = new(115, 55, 50, 6.0, 8.3, 7.7, 2.4, 780, 55, 145, 310, 95),
        ["sorghum"]     = new(85,  40, 35, 6.0, 8.2, 6.8, 3.2, 230, 32,  70, 145, 55),
        ["millet"]      = new(65,  35, 25, 6.0, 8.3, 6.0, 2.4, 255, 26,  55, 125, 48),
        ["guar"]        = new(25,  40, 25, 6.4, 8.4, 8.8, 1.3, 620, 36,  45, 115, 45),
        ["chickpea"]    = new(25,  55, 35, 6.0, 8.0, 2.0, 1.4, 780, 68, 55,  145, 55),
        ["lentil"]      = new(25,  50, 30, 6.0, 8.0, 2.0, 1.2, 840, 64, 50,  140, 50),
        ["mungbean"]    = new(25,  45, 30, 6.2, 7.8, 1.8, 1.1, 880, 50, 65,  135, 50),
        ["blackgram"]   = new(25,  45, 30, 6.0, 7.8, 2.0, 1.0, 860, 48, 60,  135, 48),
        ["kidneybeans"] = new(35,  60, 40, 5.8, 7.2, 1.5, 1.6, 820, 72, 85,  165, 60),
        ["pigeonpeas"]  = new(25,  50, 30, 5.5, 7.8, 2.5, 1.5, 790, 45, 65,  145, 55),
        ["mothbeans"]   = new(20,  40, 25, 6.0, 8.2, 3.5, 0.9, 760, 38, 45,  115, 42),
        ["banana"]      = new(180, 75, 200, 5.5, 7.5, 2.0, 24.0, 220, 420, 340, 620, 310),
        ["mango"]       = new(100, 50, 100, 5.5, 7.8, 2.5, 10.5, 440, 260, 240, 450, 230),
        ["grapes"]      = new(90,  65, 130, 6.0, 7.8, 2.5, 14.0, 460, 480, 290, 680, 290),
        ["watermelon"]  = new(100, 50, 80,  6.0, 7.5, 2.5, 22.0, 135, 135, 175, 310, 185),
        ["muskmelon"]   = new(95,  50, 75,  6.0, 7.6, 2.5, 16.0, 175, 130, 165, 290, 165),
        ["apple"]       = new(85,  50, 110, 5.8, 7.0, 1.8, 13.0, 490, 410, 260, 610, 270),
        ["orange"]      = new(100, 55, 90,  5.8, 7.6, 2.0, 16.0, 310, 340, 250, 490, 240),
        ["papaya"]      = new(140, 65, 120, 6.0, 7.2, 2.0, 28.0, 165, 210, 240, 440, 210),
        ["coconut"]     = new(90,  45, 120, 5.5, 8.0, 4.0, 8.5,  410, 260, 190, 380, 180),
        ["jute"]        = new(80,  40, 40,  5.5, 7.5, 2.5, 2.5,  470, 42,  105, 245, 85),
        ["coffee"]      = new(110, 45, 95,  5.0, 6.5, 1.5, 1.5,  2250, 390, 240, 580, 210),
        ["pomegranate"] = new(85,  45, 80,  5.8, 8.2, 4.5, 11.5, 480, 360, 230, 470, 215),
        ["soybean"]     = new(30,  60, 60,  5.5, 7.2, 5.0, 3.0,  440,  85,  95, 185,  70),
        ["canola"]      = new(110, 50, 40,  5.8, 7.8, 6.5, 2.8,  540,  65,  80, 175,  65),
        ["sunflower"]   = new(90,  50, 50,  6.0, 7.8, 4.8, 2.4,  510,  58,  75, 165,  60),
        ["date_palm"]   = new(100, 45, 120, 6.8, 8.5, 4.0, 9.0, 1150, 420, 380, 640, 290),
        ["cassava"]     = new(70,  35, 90,  4.8, 6.8, 1.5, 16.0, 115,  75,  60, 240, 110),
        ["rye"]         = new(80,  40, 40,  4.5, 7.0, 11.4, 3.8, 220,  52,  45, 155,  58),
        ["oats"]        = new(80,  40, 45,  4.7, 7.0, 5.0, 3.6,  235,  50,  45, 150,  56),
        ["potato"]      = new(140, 75, 130, 4.8, 6.5, 1.7, 24.0, 210, 520, 165, 410, 220),
        ["cowpea"]      = new(25,  45, 40,  5.2, 7.2, 4.9, 1.5,  740,  42,  45, 125,  48),
        ["faba_bean"]   = new(25,  50, 45,  6.0, 7.8, 1.6, 2.6,  480,  72,  65, 155,  58),
        ["sugar_beet"]  = new(130, 60, 110, 6.5, 8.0, 7.0, 52.0,  48, 145, 190, 330, 175),
        ["tea"]         = new(120, 40, 80,  4.2, 5.6, 1.2, 2.2, 2100, 380, 140, 720, 260),
        ["pineapple"]   = new(120, 45, 140, 4.2, 5.8, 1.5, 42.0, 220, 620, 210, 540, 290),
        ["oil_palm"]    = new(130, 50, 160, 4.5, 6.5, 2.5, 18.0, 175, 350, 120, 480, 240),
        ["rubber"]      = new(85,  40, 85,  4.4, 6.2, 1.5, 1.6, 1650, 320,  95, 520, 190),
        ["groundnut"]   = new(25,  50, 45,  5.3, 7.4, 3.2, 2.0,  780,  95,  85, 210,  75),
    };

    public sealed record ConstraintSummary(
        string PrimaryConstraintClass,
        string OverallRiskLevel,
        string ReactionClass,
        string SalinityClass,
        string SodicityClass,
        bool ConfirmedSodic,
        bool SuspectedSodic,
        bool SodicityMeasured,
        bool HumanReviewRequired,
        List<string> HumanReviewReasons,
        List<string> MissingParameters,
        List<object> Constraints,
        List<string> ExtendedFindings,
        Dictionary<string, object> Payload);

    public static ConstraintSummary ClassifySoilConstraints(AnalyzeSoilRequest s)
    {
        var missing = new List<string>();
        var constraints = new List<object>();
        var reviewReasons = new List<string>();
        var extended = new List<string>();

        // 0. Data-Plausibility & Organic Histosol Validators
        bool plausibilityBlocked = false;
        bool isHistosol = false;
        if (s.Ec == 0.0 && s.OrganicCarbon == 0.0 && (s.CecCmolKg is null or 0.0 || s.Sar is null or 0.0))
        {
            plausibilityBlocked = true;
            constraints.Add(new { axis = "Data Plausibility", severity = "Critical", rule_id = "DATA-ZERO-IMPLAUSIBLE", diagnosis = "Implausible all-zero soil chemistry (EC=0, OC=0, CEC/SAR=0). Verify lab sheet before acting." });
            reviewReasons.Add("Implausible all-zero chemistry detected — verify lab measurements before generating recommendations.");
        }
        if (s.Ph < 6.5 && s.CaCo3Pct is >= 2.0)
        {
            plausibilityBlocked = true;
            constraints.Add(new { axis = "Data Plausibility", severity = "High", rule_id = "USDA-PH-CACO3-IMPOSSIBLE", diagnosis = $"Chemical contradiction: free CaCO3 ({s.CaCo3Pct:F1}%) cannot persist in acidic soil (pH {s.Ph:F2} < 6.5). Recheck lab pH & carbonate test." });
            reviewReasons.Add($"Impossible lab pair: acidic pH ({s.Ph:F2}) with free CaCO3 ({s.CaCo3Pct:F1}%) — resolve before liming.");
        }
        if (s.OrganicCarbon >= 12.0)
        {
            isHistosol = true;
            constraints.Add(new { axis = "Organic Soil (Histosol)", severity = "Critical", rule_id = "USDA-HISTOSOL-OOD", diagnosis = $"Organic / Peat soil detected (OC {s.OrganicCarbon:F1}% >= 12% USDA Histosol threshold): outside mineral-soil calibration domain." });
            reviewReasons.Add($"Organic Histosol/Peat soil (OC {s.OrganicCarbon:F1}%) requires specialist organic-soil calibration.");
        }
        if (s.Phosphorus > 200.0)
        {
            plausibilityBlocked = true;
            constraints.Add(new { axis = "Data Plausibility", severity = "High", rule_id = "DATA-P-OUTLIER", diagnosis = $"Implausibly high Phosphorus reading ({s.Phosphorus:F1}): likely unit/entry error. Verify lab report before acting on P advice." });
            reviewReasons.Add($"Extreme Phosphorus outlier ({s.Phosphorus:F1}) requires lab verification.");
        }
        var texParts = new[] { s.SandPct, s.SiltPct, s.ClayPct }.Where(v => v.HasValue).Select(v => v!.Value).ToArray();
        if (texParts.Length == 3 && Math.Abs(texParts.Sum() - 100.0) > 5.0)
        {
            plausibilityBlocked = true;
            constraints.Add(new { axis = "Data Plausibility", severity = "High", rule_id = "DATA-TEXTURE-SUM-IMPOSSIBLE", diagnosis = $"Impossible particle-size texture percentages: Sand+Silt+Clay = {texParts.Sum():F1}% (must total ~100% ± 5%)." });
            reviewReasons.Add($"Sand + Silt + Clay sum ({texParts.Sum():F1}%) violates physical mass conservation (100%).");
        }
        else if (texParts.Length == 2 && texParts.Sum() > 102.0)
        {
            plausibilityBlocked = true;
            constraints.Add(new { axis = "Data Plausibility", severity = "High", rule_id = "DATA-TEXTURE-SUM-IMPOSSIBLE", diagnosis = $"Partial soil texture fractions already sum to {texParts.Sum():F1}% (> 100%)." });
            reviewReasons.Add($"Partial particle-size fractions exceed 100% ({texParts.Sum():F1}%).");
        }

        var pMeth = (s.PhosphorusMethod ?? "").Trim().ToLowerInvariant();
        if (pMeth.Contains("mehlich") && (s.Ph >= 7.5 || s.CaCo3Pct is >= 5.0))
        {
            constraints.Add(new { axis = "Analytical Method", severity = "High", rule_id = "METHOD-P-MEHLICH3-CALC", diagnosis = $"Mehlich-3 P extraction is NOT validated for calcareous/alkaline soils (pH {s.Ph:F2}, CaCO3 {s.CaCo3Pct}%). Re-test using Olsen (NaHCO3) or AB-DTPA." });
            reviewReasons.Add("Mehlich-3 P method unsuitable for calcareous soil; re-test with Olsen or AB-DTPA.");
        }
        else if (pMeth.Contains("ab-dtpa"))
        {
            constraints.Add(new { axis = "Analytical Method", severity = "Low", rule_id = "METHOD-P-ABDTPA-NOTE", diagnosis = "AB-DTPA P extraction yields ~0.5x numeric mg/kg of Olsen P (Soltanpour & Schwab, 1977). Confirm regional AB-DTPA table." });
        }

        // 1. Soil Reaction (pH)
        string reactionClass, reactionSev;
        if (s.Ph < 4.5)
        {
            reactionClass = "Ultra-Acidic (Severe Al/Mn Toxicity Risk)";
            reactionSev = "Critical";
            constraints.Add(new { axis = "Acidity", severity = "Critical", rule_id = "FAO-PH-01", diagnosis = $"Extreme soil acidity (pH {s.Ph:F2} < 4.5): severe Al/Mn toxicity risk; agricultural liming required." });
            reviewReasons.Add($"Extreme soil acidity (pH {s.Ph:F2}) requires lab SMP/Sikora lime-requirement buffer test before sowing.");
        }
        else if (s.Ph < 5.5)
        {
            reactionClass = "Strongly Acidic";
            reactionSev = "High";
            constraints.Add(new { axis = "Acidity", severity = "High", rule_id = "FAO-PH-02", diagnosis = $"Strongly acidic soil (pH {s.Ph:F2}): P fixation and Ca/Mg deficiency likely; liming advised." });
            if (s.Ph < 5.0)
                reviewReasons.Add($"Severe soil acidity (pH {s.Ph:F2} < 5.0) carries Al/Mn toxicity risk and requires agronomist liming verification.");
        }
        else if (s.Ph < 6.0) { reactionClass = "Moderately Acidic"; reactionSev = "Moderate"; }
        else if (s.Ph < 6.5) { reactionClass = "Slightly Acidic"; reactionSev = "Low"; }
        else if (s.Ph <= 7.5) { reactionClass = "Neutral / Optimal"; reactionSev = "None"; }
        else if (s.Ph <= 8.0) { reactionClass = "Slightly Alkaline"; reactionSev = "Low"; }
        else if (s.Ph <= 8.5)
        {
            reactionClass = "Moderately Alkaline";
            reactionSev = "Moderate";
            constraints.Add(new { axis = "Alkalinity", severity = "Moderate", rule_id = "FAO-PH-07", diagnosis = $"Moderately alkaline soil (pH {s.Ph:F2}): reduced P, Zn, Fe, and B bioavailability." });
        }
        else
        {
            reactionClass = "Strongly Alkaline";
            reactionSev = "High";
            constraints.Add(new { axis = "Alkalinity", severity = "High", rule_id = "FAO-PH-08", diagnosis = $"Strongly alkaline soil (pH {s.Ph:F2} > 8.5): micronutrient lockup and potential sodium carbonate dominance." });
            if (s.Ph > 8.8)
                reviewReasons.Add($"Strongly alkaline soil (pH {s.Ph:F2} > 8.8) requires specialist verification.");
        }

        // 2. Salinity (USDA ECe)
        string salinityClass, salinitySev;
        if (s.Ec < 2.0) { salinityClass = "Non-Saline"; salinitySev = "None"; }
        else if (s.Ec < 4.0)
        {
            salinityClass = "Slightly Saline";
            salinitySev = "Low";
            constraints.Add(new { axis = "Salinity", severity = "Low", rule_id = "USDA-EC-02", diagnosis = $"Slightly saline (EC {s.Ec:F2} dS/m): salt-sensitive legumes may see mild yield decline." });
        }
        else if (s.Ec < 8.0)
        {
            salinityClass = "Moderately Saline";
            salinitySev = "High";
            constraints.Add(new { axis = "Salinity", severity = "High", rule_id = "USDA-EC-03", diagnosis = $"Moderately saline (EC {s.Ec:F2} dS/m): restrict to salt-tolerant crops with leaching irrigation." });
        }
        else if (s.Ec < 16.0)
        {
            salinityClass = "Strongly Saline";
            salinitySev = "Critical";
            constraints.Add(new { axis = "Salinity", severity = "Critical", rule_id = "USDA-EC-04", diagnosis = $"Strongly saline (EC {s.Ec:F2} dS/m): severe osmotic stress; drainage & leaching required." });
            reviewReasons.Add($"Critical salinity (EC {s.Ec:F2} dS/m) requires reclamation specialist sign-off.");
        }
        else
        {
            salinityClass = "Very Strongly Saline";
            salinitySev = "Critical";
            constraints.Add(new { axis = "Salinity", severity = "Critical", rule_id = "USDA-EC-05", diagnosis = $"Very strongly saline (EC {s.Ec:F2} dS/m >= 16): unsuitable for crops without reclamation." });
            reviewReasons.Add($"Extreme salinity (EC {s.Ec:F2} dS/m) renders conventional crop recommendations unsafe.");
        }

        // 3. Sodicity (USDA Handbook 60 — SAR >= 13 or ESP >= 15%; EXPLICIT MISSINGNESS + Gapon consistency check!)
        bool sodicityMeasured = s.Sar.HasValue || s.EspPct.HasValue;
        bool confirmedSodic = false;
        bool suspectedSodic = false;
        bool sarEspInconsistent = false;
        double? estimatedEspPct = null;
        double? estimatedSar = null;
        if (s.Sar.HasValue && s.EspPct.HasValue)
        {
            double gapon = -0.0126 + 0.01475 * s.Sar.Value;
            double expectedEsp = gapon > -0.95 ? Math.Clamp(100.0 * gapon / (1.0 + gapon), 0.0, 100.0) : 0.0;
            if (Math.Abs(s.EspPct.Value - expectedEsp) >= 7.5)
            {
                bool mutuallyConfirmedExtremeAlkali = s.Sar.Value >= 20.0 && s.EspPct.Value >= 25.0;
                if (mutuallyConfirmedExtremeAlkali)
                {
                    constraints.Add(new
                    {
                        axis = "Data Consistency",
                        severity = "Moderate",
                        rule_id = "USDA-SAR-ESP-HIGH-ALKALI-SHIFT",
                        diagnosis = $"Both SAR ({s.Sar.Value:F1}) and ESP ({s.EspPct.Value:F1}%) independently confirm severe sodicity (Gapon predicts ESP ≈ {expectedEsp:F1}%; carbonate alkalinity can shift Gapon K_G). Computing staged provisional gypsum — confirm Schoonover GR in lab."
                    });
                    reviewReasons.Add($"Extreme alkali SAR ({s.Sar.Value:F1}) / ESP ({s.EspPct.Value:F1}%) divergence: confirm lab Schoonover GR before bulk gypsum.");
                }
                else
                {
                    sarEspInconsistent = true;
                    constraints.Add(new
                    {
                        axis = "Data Consistency",
                        severity = "High",
                        rule_id = "USDA-SAR-ESP-MISMATCH",
                        diagnosis = $"Chemical inconsistency between SAR ({s.Sar.Value:F1}) and ESP ({s.EspPct.Value:F1}%): USDA Gapon equilibrium predicts ESP ≈ {expectedEsp:F1}%. Verify lab units before applying gypsum."
                    });
                    reviewReasons.Add($"SAR ({s.Sar.Value:F1}) vs ESP ({s.EspPct.Value:F1}%) mismatch (expected ESP ≈ {expectedEsp:F1}%): re-verify lab sheet before gypsum.");
                }
            }
        }
        else if (s.Sar.HasValue && !s.EspPct.HasValue)
        {
            double gapon = -0.0126 + 0.01475 * s.Sar.Value;
            estimatedEspPct = Math.Round(gapon > -0.95 ? Math.Clamp(100.0 * gapon / (1.0 + gapon), 0.0, 100.0) : 0.0, 1);
            extended.Add($"ESP was blank — estimated at ~{estimatedEspPct:F1}% from SAR={s.Sar.Value:F1} via USDA Gapon equation (ESTIMATE; confirm via lab ESP test).");
        }
        else if (s.EspPct.HasValue && !s.Sar.HasValue)
        {
            double ecClamped = Math.Clamp(s.EspPct.Value, 0.5, 95.0);
            double esr = ecClamped / (100.0 - ecClamped);
            estimatedSar = Math.Round(Math.Max(0.0, (esr + 0.0126) / 0.01475), 1);
            extended.Add($"SAR was blank — estimated at ~{estimatedSar:F1} from ESP={s.EspPct.Value:F1}% via inverse USDA Gapon equation (ESTIMATE; confirm via lab SAR test).");
        }

        if ((s.Ec is >= 3.5 and <= 4.5) || (s.Sar is >= 11.5 and <= 14.5) || (s.EspPct is >= 13.5 and <= 16.5))
        {
            constraints.Add(new { axis = "Borderline Threshold", severity = "Low", rule_id = "USDA-BORDERLINE-RETEST", diagnosis = $"Borderline salinity/sodicity near USDA cutoffs (EC={s.Ec:F2}, SAR={s.Sar}, ESP={s.EspPct}): advise composite re-test & RSC check." });
        }
        string sodicityClass, sodicitySev;
        if (sodicityMeasured)
        {
            if ((s.EspPct ?? 0) >= 15.0 || (s.Sar ?? 0) >= 13.0)
            {
                confirmedSodic = true;
                sodicityClass = "Confirmed Sodic (USDA SAR>=13 or ESP>=15%)";
                sodicitySev = "Critical";
                constraints.Add(new { axis = "Sodicity", severity = "Critical", rule_id = "USDA-SOD-01", diagnosis = $"Lab-confirmed sodic soil (SAR={s.Sar}, ESP={s.EspPct}%): Gypsum + leaching reclamation required." });
                reviewReasons.Add("Lab-confirmed sodic soil requires Gypsum Requirement (GR) sign-off.");
            }
            else if ((s.EspPct ?? 0) >= 8.0 || (s.Sar ?? 0) >= 8.0)
            {
                sodicityClass = "Slightly Sodic / Watch";
                sodicitySev = "Moderate";
            }
            else
            {
                sodicityClass = "Non-Sodic (Entered SAR/ESP — Pending Lab QC)";
                sodicitySev = "None";
            }
        }
        else
        {
            missing.Add("SAR");
            missing.Add("ESP (%)");
            if (s.Ph >= 8.5)
            {
                suspectedSodic = true;
                sodicityClass = "Unverified — Suspected Sodic (pH >= 8.5; Lab SAR/ESP Mandatory)";
                sodicitySev = "High";
                constraints.Add(new { axis = "Sodicity", severity = "High", rule_id = "USDA-SOD-UNVERIFIED-ALK", diagnosis = $"High pH ({s.Ph:F2}) without SAR/ESP: sodicity is suspected but UNVERIFIED. Do not apply Gypsum without lab GR/SAR/ESP test." });
                reviewReasons.Add("SAR/ESP missing on strongly alkaline soil (pH >= 8.5): laboratory sodicity verification required before gypsum prescription.");
            }
            else
            {
                sodicityClass = "Unverified (SAR/ESP Not Measured)";
                sodicitySev = "Unknown";
            }
        }

        // 4. Unified Scientific Constraint Class
        string primaryClass;
        if (plausibilityBlocked) primaryClass = "Data Quality Contradiction / Implausible Lab Input";
        else if (isHistosol) primaryClass = "Organic / Peat Soil (Histosol — OOD)";
        else if (s.Ph < 5.5 && s.Ec >= 4.0) primaryClass = "Acid-Saline Hazard";
        else if (s.Ph < 4.5) primaryClass = "Ultra-Acidic Soil Hazard";
        else if (s.Ph < 5.5) primaryClass = "Acidic Soil Constraint";
        else if (s.Ec >= 16.0 && confirmedSodic) primaryClass = "Extreme Saline-Sodic (Unreclaimable by Routine Means)";
        else if (s.Ec >= 4.0 && confirmedSodic) primaryClass = "Saline-Sodic (USDA Confirmed)";
        else if (s.Ec >= 4.0 && suspectedSodic) primaryClass = "Saline (Sodicity Unverified — Test SAR/ESP)";
        else if (s.Ec >= 4.0) primaryClass = sodicityMeasured ? "Saline (Non-Sodic)" : "Saline (SAR/ESP Not Measured)";
        else if (confirmedSodic) primaryClass = "Sodic (Non-Saline — USDA Confirmed)";
        else if (suspectedSodic) primaryClass = "Strongly Alkaline (Sodicity Unverified — Test SAR/ESP)";
        else if (s.Ph >= 8.5 && sodicityMeasured) primaryClass = sodicitySev == "Moderate" ? "Alkaline / Sodicity Watch (Non-Sodic — Test RSC)" : "Strongly Alkaline (Non-Sodic — Entered SAR/ESP)";
        else if (s.OrganicCarbon < 0.40) primaryClass = "Severe Organic Carbon Depletion";
        else primaryClass = "Normal / No Major Salt-Acid Hazard";

        // 5. Explicit Missingness Tracking for Optional Extended Lab Parameters
        if (!s.CecCmolKg.HasValue) missing.Add("CEC (cmol+/kg)");
        else if (s.CecCmolKg < 10.0) extended.Add($"Low CEC ({s.CecCmolKg:F1} cmol+/kg): high nutrient leaching risk; split fertilizers into 3+ doses.");

        if (!s.CaCo3Pct.HasValue) missing.Add("CaCO3 (%)");
        else if (s.CaCo3Pct >= 10.0) extended.Add($"Strongly calcareous soil (CaCO3 {s.CaCo3Pct:F1}%): band-place P and monitor DTPA-Zn/Fe.");

        if (!s.ZincMgKg.HasValue) missing.Add("Zinc (DTPA mg/kg)");
        else if (s.ZincMgKg < 0.6)
        {
            extended.Add($"Zinc deficient ({s.ZincMgKg:F2} mg/kg < 0.6 NFDC critical): apply ZnSO4 (33%) @ 12.5 kg/ha.");
            if (s.Phosphorus >= 80.0)
                extended.Add("P-Zn Antagonism Alert: high soil Phosphorus suppresses Zinc uptake; apply ZERO DAP and prioritize ZnSO4.");
        }

        // Climate & Hydrology Caveats (FAO-56, FAO EcoCrop, FAO-29 / WAPDA)
        var texLow = (s.SoilTexture ?? "").Trim().ToLowerInvariant();
        var irrLow = (s.IrrigationSource ?? "").Trim().ToLowerInvariant();
        bool confirmedIrrigated = irrLow is "canal" or "tubewell" or "conjunctive" or "drip" or "sprinkler";
        if (s.Rainfall >= 200.0 && texLow.Contains("clay"))
        {
            constraints.Add(new { axis = "Drainage & Hydrology", severity = "High", rule_id = "FAO-DRAIN-WATERLOG", diagnosis = $"High monsoon rainfall ({s.Rainfall:F0} mm) on Clay soil creates waterlogging/anoxia risk: provide surface drainage and favor flood-tolerant crops (rice)." });
            extended.Add($"Waterlogging & drainage risk: Clay soil under {s.Rainfall:F0} mm rainfall requires surface drainage.");
        }
        else if (s.Rainfall <= 25.0 && !confirmedIrrigated)
        {
            constraints.Add(new { axis = "Moisture Regime", severity = "Moderate", rule_id = "FAO-MOIST-LIMITED", diagnosis = $"Moisture-limited / rainfed regime ({s.Rainfall:F0} mm rainfall): scale fertilizer conservatively unless irrigation is confirmed." });
        }

        // Irrigation Water Quality Evaluation + FAO-29 Leaching Requirement (LR) & 3-Season Salinity Accumulation Model
        double lfAssumed = texLow.Contains("clay") ? 0.10 : (texLow.Contains("sand") ? 0.25 : 0.15);
        double concFactor = texLow.Contains("clay") ? 2.1 : (texLow.Contains("sand") ? 1.1 : 1.5);
        double relaxRate = texLow.Contains("clay") ? 0.38 : (texLow.Contains("sand") ? 0.55 : 0.45);
        double? lrModPct = null, lrTolPct = null, extraWaterPct = null, eceEq = null, eceS1 = null, eceS3 = null, waterGypsumKg1000m3 = null;
        string accumRisk = "Not Measured";
        if (s.WaterEcDsM.HasValue)
        {
            double ecwVal = Math.Max(0.0, s.WaterEcDsM.Value);
            double denomMod = 5.0 * 3.0 - ecwVal;
            lrModPct = denomMod <= 0 ? 100.0 : Math.Round(Math.Clamp(100.0 * ecwVal / denomMod, 0.0, 85.0), 1);
            double denomTol = 5.0 * 6.0 - ecwVal;
            lrTolPct = denomTol <= 0 ? 100.0 : Math.Round(Math.Clamp(100.0 * ecwVal / denomTol, 0.0, 85.0), 1);
            double lrFrac = lrModPct.Value / 100.0;
            extraWaterPct = lrFrac < 0.85 ? Math.Round((lrFrac / (1.0 - lrFrac)) * 100.0, 1) : null;
            eceEq = Math.Round(concFactor * ecwVal, 2);
            if (eceEq.Value > s.Ec)
            {
                eceS1 = Math.Round(s.Ec + (eceEq.Value - s.Ec) * (1.0 - Math.Exp(-relaxRate * 1.0)), 2);
                eceS3 = Math.Round(s.Ec + (eceEq.Value - s.Ec) * (1.0 - Math.Exp(-relaxRate * 3.0)), 2);
            }
            else
            {
                eceS1 = Math.Round(s.Ec + (eceEq.Value - s.Ec) * 0.25, 2);
                eceS3 = Math.Round(s.Ec + (eceEq.Value - s.Ec) * 0.55, 2);
            }
        }
        if (s.WaterRscMeqL is > 1.25)
            waterGypsumKg1000m3 = Math.Round((s.WaterRscMeqL.Value - 1.25) * 86.1, 1);

        bool wqCrit = false, wqHigh = false, wqMod = false;
        string wqStatus = "Not Measured";
        if (s.WaterEcDsM.HasValue || s.WaterSar.HasValue || s.WaterRscMeqL.HasValue)
        {
            accumRisk =
                ((eceS3 is >= 6.0) || (lrModPct is >= 40.0) || (s.WaterRscMeqL is > 2.5) || (s.WaterSar is > 15.0)) ? "Critical" :
                ((eceS3 is >= 4.0) || (lrModPct is >= 20.0) || (s.WaterSar is > 10.0)) ? "High" :
                ((eceS3 is >= 2.0) || (lrModPct is >= 10.0) || (s.WaterRscMeqL is >= 1.25)) ? "Moderate" : "Low";
            wqStatus = "Safe";
            if (s.WaterEcDsM is > 3.0)
            {
                wqStatus = "Unsuitable / Hazardous"; wqCrit = true;
                constraints.Add(new { axis = "Irrigation Water Salinity", severity = "Critical", rule_id = "FAO29-ECW-02", diagnosis = $"Severe irrigation water salinity (ECw {s.WaterEcDsM:F2} dS/m > 3.0, FAO-29): projects root-zone ECe ~{1.5 * s.WaterEcDsM:F1} dS/m; blend with canal water and restrict to salt-tolerant crops with leaching." });
                reviewReasons.Add($"Severe irrigation water salinity (ECw {s.WaterEcDsM:F2} dS/m > 3.0) requires leaching/blending verification.");
            }
            else if (s.WaterEcDsM is >= 0.7)
            {
                if (wqStatus == "Safe") wqStatus = "Marginal / Slight-to-Moderate Restriction";
                wqMod = true;
                constraints.Add(new { axis = "Irrigation Water Salinity", severity = "Moderate", rule_id = "FAO29-ECW-01", diagnosis = $"Moderate irrigation water salinity (ECw {s.WaterEcDsM:F2} dS/m, FAO-29): apply periodic leaching fraction and prefer conjunctive canal blending." });
            }
            if (s.WaterSar is > 10.0)
            {
                wqStatus = "Unsuitable / Hazardous";
                string sarwSev = s.WaterSar > 15.0 ? "Critical" : "High";
                if (sarwSev == "Critical") wqCrit = true; else wqHigh = true;
                constraints.Add(new { axis = "Irrigation Water Sodicity", severity = sarwSev, rule_id = "FAO29-SARW-02", diagnosis = $"High sodic irrigation water hazard (SARw {s.WaterSar:F1} > 10.0, FAO-29/WAPDA): install gypsum bed in watercourse or blend with canal water." });
                reviewReasons.Add($"High sodic irrigation water (SARw {s.WaterSar:F1} > 10) threatens secondary soil sodification.");
            }
            else if (s.WaterSar is >= 6.0)
            {
                if (wqStatus == "Safe") wqStatus = "Marginal / Slight-to-Moderate Restriction";
                wqMod = true;
                constraints.Add(new { axis = "Irrigation Water Sodicity", severity = "Moderate", rule_id = "FAO29-SARW-01", diagnosis = $"Marginal sodic irrigation water (SARw {s.WaterSar:F1}, FAO-29): monitor topsoil infiltration and crusting." });
            }
            if (s.WaterRscMeqL is > 2.5)
            {
                wqStatus = "Unsuitable / Hazardous"; wqCrit = true;
                constraints.Add(new { axis = "Irrigation Water Bicarbonate (RSC)", severity = "Critical", rule_id = "WAPDA-RSC-02", diagnosis = $"Unsuitable high-RSC irrigation water (RSC {s.WaterRscMeqL:F2} meq/L > 2.5, WAPDA/USDA): neutralize with gypsum (0.0861 kg/m³ per meq/L excess RSC)." });
                reviewReasons.Add($"High-RSC irrigation water ({s.WaterRscMeqL:F2} meq/L > 2.5) requires gypsum neutralization or canal blending.");
            }
            else if (s.WaterRscMeqL is >= 1.25)
            {
                if (wqStatus == "Safe") wqStatus = "Marginal / Slight-to-Moderate Restriction";
                wqMod = true;
                constraints.Add(new { axis = "Irrigation Water Bicarbonate (RSC)", severity = "Moderate", rule_id = "WAPDA-RSC-01", diagnosis = $"Marginal RSC irrigation water ({s.WaterRscMeqL:F2} meq/L, 1.25–2.5 WAPDA watch band): blend with canal water and monitor soil pH/ESP." });
            }
            extended.Add($"Irrigation water quality ({(string.IsNullOrEmpty(irrLow) ? "measured" : irrLow)}): {wqStatus} (ECw={s.WaterEcDsM}, SARw={s.WaterSar}, RSC={s.WaterRscMeqL} meq/L).");
        }
        if (s.Temperature >= 44.0)
        {
            constraints.Add(new { axis = "Thermal Stress", severity = "Critical", rule_id = "FAO-HEAT-LETHAL", diagnosis = $"Lethal extreme heat ({s.Temperature:F1}°C >= 44°C, FAO EcoCrop): exceeds survival envelope of conventional annual crops; only oasis perennials (date palm) or protected shade-house systems are feasible." });
            reviewReasons.Add($"Lethal extreme heat ({s.Temperature:F1}°C >= 44°C) renders standard annual crop recommendations unsafe.");
        }
        else if (s.Temperature >= 40.0)
            constraints.Add(new { axis = "Thermal Stress", severity = "High", rule_id = "FAO-HEAT-STRESS", diagnosis = $"Extreme heat stress ({s.Temperature:F1}°C >= 40°C): prioritize heat-tolerant crops and early-morning irrigation." });
        else if (s.Temperature <= 5.0)
            constraints.Add(new { axis = "Thermal Stress", severity = "Moderate", rule_id = "FAO-COLD-FROST", diagnosis = $"Cold / frost highland stress ({s.Temperature:F1}°C <= 5°C): restrict sowing to frost-hardy Rabi crops." });

        if (!s.IronMgKg.HasValue) missing.Add("Iron (DTPA mg/kg)");
        else if (s.IronMgKg < 4.5) extended.Add($"Iron deficient ({s.IronMgKg:F2} mg/kg < 4.5): foliar FeSO4 (0.5%) + organic chelates advised.");

        if (!s.BoronMgKg.HasValue) missing.Add("Boron (mg/kg)");
        else if (s.BoronMgKg < 0.5) extended.Add($"Boron deficient ({s.BoronMgKg:F2} mg/kg < 0.5): apply Borax (11% B) @ 9.0 kg/ha (~1.0 kg elemental B/ha) cautiously; confirm rate with local lab.");
        else if (s.BoronMgKg > 2.0)
        {
            extended.Add($"Boron toxicity risk ({s.BoronMgKg:F2} mg/kg > 2.0): avoid boron fertilizers and leach with low-B water.");
            constraints.Add(new { axis = "Micronutrient Toxicity", severity = s.BoronMgKg >= 3.0 ? "Critical" : "High", rule_id = "FAO-B-TOXIC", diagnosis = $"Boron toxicity risk ({s.BoronMgKg:F2} mg/kg > 2.0): avoid boron fertilizers, leach with low-B water (<0.7 mg/L), and avoid B-sensitive pulses." });
            if (s.BoronMgKg >= 3.0)
                reviewReasons.Add($"High soil Boron toxicity ({s.BoronMgKg:F2} mg/kg >= 3.0 mg/kg) requires specialist leaching and B-tolerant crop verification.");
        }

        if (!s.BulkDensityGCm3.HasValue) missing.Add("Bulk Density (g/cm3)");
        else if (s.BulkDensityGCm3 >= 1.60)
        {
            extended.Add($"Compaction risk (Bulk Density {s.BulkDensityGCm3:F2} g/cm3 >= 1.60): deep chiseling advised.");
            constraints.Add(new { axis = "Physical Compaction", severity = "Moderate", rule_id = "FAO-BD-COMPACT", diagnosis = $"Root-zone compaction risk (Bulk Density {s.BulkDensityGCm3:F2} g/cm3 >= 1.60): subsoiling and organic matter advised." });
        }

        if (s.Phosphorus < 20.0)
        {
            constraints.Add(new { axis = "Phosphorus", severity = "High", rule_id = "NFDC-P-DEF", diagnosis = $"Available Phosphorus deficient ({s.Phosphorus:F1} kg/ha < 20 kg/ha; Olsen P < ~9 mg/kg): band-place DAP at sowing." });
            extended.Add($"Phosphorus deficient ({s.Phosphorus:F1} kg/ha): prioritize basal DAP band placement near seed furrow.");
        }
        if (s.Potassium < 30.0)
        {
            constraints.Add(new { axis = "Potassium", severity = "Moderate", rule_id = "NFDC-K-DEF", diagnosis = $"Available Potassium deficient ({s.Potassium:F1} kg/ha < 30 kg/ha): apply Muriate of Potash (MOP 0-0-60) at basal." });
            extended.Add($"Potassium deficient ({s.Potassium:F1} kg/ha): basal MOP application recommended.");
        }

        if (!s.SoilDepthCm.HasValue) missing.Add("Soil Depth (cm)");
        else if (s.SoilDepthCm < 10.0)
        {
            extended.Add($"Very shallow sampling/root depth ({s.SoilDepthCm:F0} cm): verify effective root zone before planting deep crops.");
            constraints.Add(new { axis = "Rooting Depth", severity = "Moderate", rule_id = "FAO-DEPTH-SHALLOW", diagnosis = $"Very shallow effective soil depth ({s.SoilDepthCm:F0} cm < 10 cm): deep-rooted crops restricted." });
        }

        bool highClimateOrDrain = s.Temperature >= 40.0 || (s.Rainfall >= 200.0 && texLow.Contains("clay"));
        string overallRisk =
            (plausibilityBlocked || isHistosol || reactionSev == "Critical" || salinitySev == "Critical" || sodicitySev == "Critical" || wqCrit || s.BoronMgKg is >= 3.0 || s.Temperature >= 44.0) ? "Critical" :
            (reactionSev == "High" || salinitySev == "High" || sodicitySev == "High" || sarEspInconsistent || s.BoronMgKg is > 2.0 || highClimateOrDrain || s.Phosphorus < 20.0 || wqHigh) ? "High" :
            (reactionSev == "Moderate" || salinitySev == "Moderate" || s.OrganicCarbon < 0.40 || s.BulkDensityGCm3 is >= 1.60 || s.SoilDepthCm is < 10.0 || s.Temperature <= 5.0 || (s.Rainfall <= 25.0 && !confirmedIrrigated) || s.Nitrogen < 40.0 || s.Potassium < 30.0 || wqMod) ? "Moderate" : "Low";

        bool anyNutrientDef =
            s.Phosphorus < 20.0
            || s.Potassium < 30.0
            || (s.ZincMgKg is < 0.6)
            || (s.IronMgKg is < 4.5)
            || (s.BoronMgKg is < 0.5);
        bool isBorderline =
            (s.Ec is >= 3.5 and <= 4.5)
            || (s.Sar is >= 11.5 and <= 14.5)
            || (s.EspPct is >= 13.5 and <= 16.5);
        bool mehlichCalcWarn = pMeth.Contains("mehlich") && (s.Ph >= 7.5 || s.CaCo3Pct is >= 5.0);

        string diagnosticState =
            (isHistosol || s.Ec > 10.0 || s.Ph > 9.8 || s.Ph < 3.8 || s.Temperature >= 46.0) ? "OUT_OF_DOMAIN" :
            (plausibilityBlocked || sarEspInconsistent || mehlichCalcWarn || (suspectedSodic && !sodicityMeasured)) ? "EXPERT_REVIEW" :
            (overallRisk == "Critical" || s.Ec >= 8.0 || confirmedSodic || s.Ph < 5.0 || s.Ph > 8.8) ? "SEVERE" :
            (overallRisk == "High" || s.Ec >= 4.0 || s.Ph < 5.5 || anyNutrientDef || s.Nitrogen < 40.0 || s.OrganicCarbon < 0.40) ? "CONSTRAINED" :
            (overallRisk == "Moderate" || isBorderline || sodicitySev == "Moderate" || salinitySev == "Low" || reactionSev is ("Low" or "Moderate") || s.OrganicCarbon < 0.75) ? "WATCH" :
            "NORMAL";

        var uncertaintySources = new List<string>();
        if (!sodicityMeasured) uncertaintySources.Add("SAR and ESP not measured — sodicity status is unverified (never assumed zero).");
        if (!s.CecCmolKg.HasValue) uncertaintySources.Add("CEC not measured — gypsum/lime buffering and nutrient retention capacity estimated.");
        if (string.IsNullOrWhiteSpace(s.PhMethod)) uncertaintySources.Add("Soil pH extraction medium unspecified (assumed H2O; CaCl2 reads ~0.5 units lower).");
        if (string.IsNullOrWhiteSpace(s.PhosphorusMethod)) uncertaintySources.Add("Phosphorus extraction method unspecified (assumed Olsen NaHCO3).");
        if (sarEspInconsistent) uncertaintySources.Add("Measured SAR and ESP diverge beyond USDA Gapon equilibrium (>7.5% difference).");
        if (isBorderline) uncertaintySources.Add("Key readings sit within ±10% of USDA classification cutoffs — lab error may shift class.");
        if (plausibilityBlocked) uncertaintySources.Add("Data plausibility contradiction detected — chemical values require lab verification.");
        if (isHistosol) uncertaintySources.Add("Organic Histosol/Peat soil (OC >= 12%) lies outside mineral-soil ML training domain.");

        bool isSa = false, isUsEu = false;
        if (!string.IsNullOrWhiteSpace(s.Region))
        {
            foreach (var t in SaTokens)
                if (s.Region.Contains(t, StringComparison.OrdinalIgnoreCase)) { isSa = true; break; }
            if (!isSa)
                foreach (var t in UsEuTokens)
                    if (s.Region.Contains(t, StringComparison.OrdinalIgnoreCase)) { isUsEu = true; break; }
        }
        string geoDomainNote = isSa
            ? "South Asia regional calibration note: Tier 2 global lab transfer shows ~64.9% accuracy on South Asian WoSIS holdouts vs ~80.3% on USDA states; deterministic USDA/FAO/NFDC rules anchor safety & diagnoses until Tier 1 local lab retraining."
            : isUsEu
                ? "Temperate US/EU/Canada domain note: Higher Tier 2 laboratory coverage (USDA SSURGO / EU LUCAS ~80.3% benchmark); verify local soil-test extraction method (Olsen vs Mehlich-3 vs Bray) and regional crop variety."
                : "Global cross-regional domain note: Outside primary USDA/EU/South Asia Tier 2 calibration zones; confidence is discounted accordingly and deterministic soil-hazard rules govern safety.";

        double diagConf = 96.0
            - (plausibilityBlocked ? 35.0 : 0.0)
            - (isHistosol ? 30.0 : (diagnosticState == "OUT_OF_DOMAIN" ? 24.0 : 0.0))
            - (sarEspInconsistent ? 22.0 : 0.0)
            - (!sodicityMeasured ? (12.0 + (s.Ph >= 8.5 ? 10.0 : 0.0)) : 0.0)
            - (isBorderline ? 8.0 : 0.0)
            - (string.IsNullOrWhiteSpace(s.PhMethod) ? 4.0 : 0.0)
            - (string.IsNullOrWhiteSpace(s.PhosphorusMethod) ? 3.5 : 0.0)
            - (!isUsEu ? (isSa ? 2.0 : 3.5) : 0.0)
            - 1.5 * Math.Min(6, missing.Count);
        diagConf = Math.Round(Math.Clamp(diagConf, 15.0, 96.0), 1);

        double cropConf = 92.0
            - (!isUsEu ? (isSa ? 6.5 : 11.0) : 0.0)
            - ((plausibilityBlocked || isHistosol) ? 35.0 : (diagnosticState == "OUT_OF_DOMAIN" ? 22.0 : 0.0))
            - Math.Min(18.0, Math.Max(0.0, (s.Ec - 4.0) * 1.6))
            - Math.Min(12.0, Math.Max(0.0, (5.5 - s.Ph) * 8.0))
            - Math.Min(12.0, Math.Max(0.0, (s.Ph - 8.5) * 10.0))
            - ((!sodicityMeasured && s.Ph >= 8.5) ? 10.0 : 0.0)
            - ((s.Temperature >= 38.0 || s.Temperature <= 11.0) ? 6.0 : ((s.Temperature >= 34.0 || s.Temperature <= 14.0) ? 2.5 : 0.0))
            - ((s.Rainfall >= 1000.0 || (s.Rainfall < 50.0 && !confirmedIrrigated)) ? 4.5 : 0.0)
            - (string.IsNullOrEmpty(irrLow) ? 3.0 : 0.0)
            - (!s.SoilDepthCm.HasValue ? 5.5 : 0.0)
            - (string.IsNullOrWhiteSpace(s.Region) ? 4.0 : 0.0)
            - 1.5 * Math.Min(6, missing.Count);
        cropConf = Math.Round(Math.Clamp(cropConf, 15.0, 94.0), 1);

        double fertConf = 93.0
            - (!isSa ? (isUsEu ? 5.0 : 8.5) : 0.0)
            - ((plausibilityBlocked || isHistosol) ? 45.0 : (diagnosticState == "OUT_OF_DOMAIN" ? 24.0 : 0.0))
            - (mehlichCalcWarn ? 20.0 : 0.0)
            - ((confirmedSodic && !s.CecCmolKg.HasValue) ? 15.0 : 0.0)
            - (s.Ph < 5.5 ? 12.0 : 0.0)
            - ((s.Ph >= 8.0 || s.CaCo3Pct is >= 10.0) ? 5.0 : 0.0)
            - ((s.WaterEcDsM is > 2.5 || s.WaterRscMeqL is > 2.5) ? 4.0 : 0.0)
            - (string.IsNullOrWhiteSpace(s.PhosphorusMethod) ? 6.0 : 0.0)
            - 2.0 * Math.Min(5, missing.Count);
        fertConf = Math.Round(Math.Clamp(fertConf, 12.0, 94.0), 1);

        var uncertaintyProfile = new
        {
            diagnosis_confidence_pct = diagConf,
            crop_suitability_confidence_pct = cropConf,
            fertilizer_confidence_pct = fertConf,
            missing_information_count = missing.Count,
            regional_calibration_tier = isUsEu ? "Tier-2 US/EU Benchmark" : (isSa ? "Tier-2 South Asia (NFDC Rules + WoSIS)" : "Global Uncalibrated Region (Rules-Governed)"),
            geographic_domain_note = geoDomainNote,
            uncertainty_sources = uncertaintySources
        };

        var payload = new Dictionary<string, object>
        {
            ["rule_engine_version"] = RuleEngineVersion,
            ["authority_standard"] = "USDA Handbook 60 / FAO Soils Bulletin / NFDC-PARC",
            ["diagnostic_state"] = diagnosticState,
            ["primary_constraint_class"] = primaryClass,
            ["overall_risk_level"] = overallRisk,
            ["plausibility_blocked"] = plausibilityBlocked,
            ["is_histosol"] = isHistosol,
            ["soil_reaction"] = new { @class = reactionClass, severity = reactionSev, ph = Math.Round(s.Ph, 2), method = s.PhMethod ?? "Assumed H2O" },
            ["salinity"] = new { @class = salinityClass, severity = salinitySev, ec_dsm = Math.Round(s.Ec, 2) },
            ["sodicity"] = new { @class = sodicityClass, severity = sodicitySev, measured = sodicityMeasured, confirmed_sodic = confirmedSodic, suspected_sodic = suspectedSodic, sar = s.Sar, esp_pct = s.EspPct, estimated_esp_pct = estimatedEspPct, estimated_sar = estimatedSar, sar_esp_inconsistent = sarEspInconsistent },
            ["irrigation_water_quality"] = new
            {
                irrigation_source = string.IsNullOrEmpty(irrLow) ? "unspecified" : irrLow,
                water_ec_ds_m = s.WaterEcDsM,
                water_sar = s.WaterSar,
                water_rsc_meq_l = s.WaterRscMeqL,
                assumed_leaching_fraction = lfAssumed,
                concentration_factor_x = concFactor,
                projected_root_zone_ece_ds_m = eceEq,
                projected_ece_season_1_ds_m = eceS1,
                projected_ece_season_3_ds_m = eceS3,
                leaching_requirement_moderate_crop_pct = lrModPct,
                leaching_requirement_tolerant_crop_pct = lrTolPct,
                extra_leaching_water_pct = extraWaterPct,
                water_gypsum_kg_per_1000m3 = waterGypsumKg1000m3,
                three_season_accumulation_risk = accumRisk,
                formula_reference = "FAO Irrigation & Drainage Paper 29 (Ayers & Westcot, 1985): LR = ECw / (5*ECe_crop - ECw)",
                status = wqStatus
            },
            ["constraints"] = constraints,
            ["extended_findings"] = extended,
            ["missing_parameters"] = missing,
            ["uncertainty_profile"] = uncertaintyProfile,
            ["human_review_required"] = reviewReasons.Count > 0,
            ["human_review_reasons"] = reviewReasons
        };

        return new ConstraintSummary(
            primaryClass, overallRisk, reactionClass, salinityClass, sodicityClass,
            confirmedSodic, suspectedSodic, sodicityMeasured, reviewReasons.Count > 0,
            reviewReasons, missing, constraints, extended, payload);
    }

    public sealed record PrescriptionResult(
        double UreaKgHa, double DapKgHa, double MopKgHa, double NFromDapKgHa,
        double FertAndAmendCostUsdHa, List<object> Amendments, object FullPrescriptionObject);

    public static PrescriptionResult CalculatePrescription(AnalyzeSoilRequest s, string targetCrop, ConstraintSummary diag, bool includeTracePayload = true)
    {
        var bench = Benchmarks.GetValueOrDefault(targetCrop, Benchmarks["maize"]);
        bool blocked = (diag.Payload.TryGetValue("plausibility_blocked", out var pb) && pb is true)
            || (diag.Payload.TryGetValue("is_histosol", out var ih) && ih is true);
        if (blocked)
        {
            var holdAmends = new List<object>
            {
                new { material = "Prescription WITHHELD — Data Plausibility or Histosol Specialist Review Required", dosage = "0 kg/ha until lab discrepancy is resolved", rule_id = "AMEND-HOLD-PLAUSIBILITY" }
            };
            var holdObj = new
            {
                rule_engine_version = RuleEngineVersion,
                table_version = PriceTableVersion,
                target_crop = targetCrop.ToLowerInvariant(),
                commercial_fertilizers_kg_ha = new { urea_46_0_0 = 0.0, dap_18_46_0 = 0.0, mop_0_0_60 = 0.0 },
                soil_amendments = holdAmends,
                estimated_fertilizer_and_amendment_cost_usd_ha = 0.0,
                application_schedule = new[] { "HOLD: Resolve flagged laboratory plausibility contradiction or Histosol review before applying fertilizers." },
                soil_constraints = diag.Payload
            };
            return new PrescriptionResult(0, 0, 0, 0, 0, holdAmends, holdObj);
        }

        double pMult = (s.PhosphorusMethod ?? "").Contains("ab-dtpa", StringComparison.OrdinalIgnoreCase) ? 1.60 : 1.15;
        double p2o5Gap = Math.Max(0, bench.P2O5Req - s.Phosphorus * pMult);
        double k2oGap = Math.Max(0, bench.K2OReq - s.Potassium * 0.90);

        double dapKg = Math.Round(p2o5Gap / 0.46, 1);
        double nFromDap = Math.Round(dapKg * 0.18, 1);
        double nFromOc = Math.Round(Math.Min(25.0, Math.Max(0.0, (s.OrganicCarbon - 1.0) * 14.0)), 1);
        double grossNGap = Math.Max(0, bench.NReq - s.Nitrogen * 0.65);
        double netNGap = Math.Max(0, grossNGap - nFromDap - nFromOc);
        double ureaKg = Math.Round(netNGap / 0.46, 1);
        double mopKg = Math.Round(k2oGap / 0.60, 1);

        var amendments = new List<object>();
        double limeT = 0, gypsumT = 0, compostT = 0, zincKg = 0, ironKg = 0, boraxKg = 0;
        string gypsumFormulaNote = "Not applicable (soil is non-sodic or gypsum withheld pending lab confirmation).";

        bool sarEspMismatch = diag.HumanReviewReasons.Any(r => r.Contains("mismatch", StringComparison.OrdinalIgnoreCase));
        string? limeFormulaNote = null;
        if (s.Ph < 5.5)
        {
            double phDeficit = Math.Min(3.5, Math.Max(0.0, 6.2 - s.Ph));
            var texLime = (s.SoilTexture ?? "loamy").Trim().ToLowerInvariant();
            double bufferMult;
            string bufferBasis;
            if (s.CecCmolKg is > 0)
            {
                bufferMult = Math.Clamp(Math.Pow(s.CecCmolKg.Value / 12.0, 0.55), 0.72, 1.90);
                bufferBasis = $"CEC={s.CecCmolKg.Value:F1} cmol+/kg (buffer factor {bufferMult:F2}x)";
            }
            else if (texLime.Contains("clay"))
            {
                bufferMult = 1.25;
                bufferBasis = "Clay texture buffer factor 1.25x (CEC unmeasured)";
            }
            else if (texLime.Contains("sand"))
            {
                bufferMult = 0.80;
                bufferBasis = "Sandy texture buffer factor 0.80x (CEC unmeasured)";
            }
            else
            {
                bufferMult = 1.00;
                bufferBasis = "Loam reference buffer factor 1.00x (CEC unmeasured)";
            }
            limeT = Math.Round(Math.Max(1.0, phDeficit * 2.2 * bufferMult), 2);
            limeFormulaNote = $"Lime (t/ha) = max(1.0, min(3.5, 6.2 - {s.Ph:F2}) * 2.2 * {bufferMult:F2}) = {limeT} t/ha [{bufferBasis}]";
            amendments.Add(new { material = "Agricultural Lime (CaCO3, >=85% CCE)", dosage = $"{limeT} t/ha (provisional — confirm via lab SMP/Sikora buffer pH test; {bufferBasis})", quantity_kg_ha = Math.Round(limeT * 1000.0, 0), rule_id = "AMEND-LIME-ACID" });
        }
        else if (diag.ConfirmedSodic && sarEspMismatch)
        {
            amendments.Add(new { material = "Gypsum WITHHELD — Resolve SAR/ESP Laboratory Contradiction First", dosage = "0 t/ha until mismatched SAR & ESP readings are rechecked", rule_id = "AMEND-GYPSUM-HOLD" });
        }
        else if (diag.ConfirmedSodic)
        {
            // Standard USDA/Schoonover formula: GR_pure (t/ha) = 0.00086 * (ESP_i - 10) * CEC * depth_cm * bulk_density
            double effDepth = s.SoilDepthCm ?? 15.0;
            double effBd = s.BulkDensityGCm3 ?? 1.4;
            double effEsp = s.EspPct ?? (s.Sar.HasValue
                ? Math.Clamp(100.0 * (-0.0126 + 0.01475 * s.Sar.Value) / (1.0 + (-0.0126 + 0.01475 * s.Sar.Value)), 15.0, 60.0)
                : 20.0);
            double pureGr;
            if (s.CecCmolKg.HasValue && effEsp > 10.0)
            {
                pureGr = Math.Round(0.00086 * (effEsp - 10.0) * s.CecCmolKg.Value * effDepth * effBd, 2);
                gypsumT = Math.Round(pureGr / 0.75, 2);
                gypsumFormulaNote = $"USDA Schoonover formula GR_pure = 0.00086 * ({effEsp:F1}-10) * {s.CecCmolKg.Value} * {effDepth:F0}cm * {effBd:F2} = {pureGr} t/ha pure ({gypsumT} t/ha @ 75% commercial purity)";
            }
            else
            {
                pureGr = 3.0;
                gypsumT = 4.0;
                gypsumFormulaNote = "Provisional USDA/PARC sodic baseline (CEC missing; run lab GR test before application)";
            }
            string stagedNote = gypsumT > 5.0
                ? " — apply in staged/split doses (<=5 t/ha per pass) across leaching cycles with follow-up EC/ESP lab retest"
                : "";
            amendments.Add(new
            {
                material = "Agricultural Gypsum (CaSO4·2H2O, 75% commercial purity)",
                dosage = $"{pureGr} t/ha pure ({gypsumT} t/ha @ 75% purity) + 15–20 cm leaching irrigation{stagedNote}",
                pure_gypsum_t_ha = pureGr,
                commercial_gypsum_75pct_t_ha = gypsumT,
                staged_application_required = gypsumT > 5.0,
                rule_id = "AMEND-GYPSUM-SODIC"
            });
        }
        else if (diag.SuspectedSodic)
        {
            amendments.Add(new { material = "Gypsum Dose WITHHELD — Lab SAR/ESP & GR Test Required", dosage = "0 t/ha until laboratory confirmation", rule_id = "AMEND-GYPSUM-HOLD" });
        }

        if (s.OrganicCarbon < 0.65)
        {
            compostT = s.OrganicCarbon < 0.40 ? 8.0 : 5.0;
            amendments.Add(new { material = "Well-Decomposed FYM / Compost", dosage = $"{compostT} t/ha incorporated 14 days pre-sowing", rule_id = "AMEND-OM-01" });
        }

        if (s.ZincMgKg.HasValue && s.ZincMgKg < 0.6)
        {
            string znTier;
            if (s.ZincMgKg.Value < 0.30) { zincKg = 18.0; znTier = "Severe deficiency (< 0.30 mg/kg)"; }
            else if (s.ZincMgKg.Value < 0.45) { zincKg = 15.0; znTier = "Moderate deficiency (0.30–0.45 mg/kg)"; }
            else { zincKg = 10.0; znTier = "Mild deficiency (0.45–0.60 mg/kg)"; }
            amendments.Add(new { material = "Zinc Sulfate (ZnSO4 33% Zn)", dosage = $"{zincKg} kg/ha basal application ({znTier})", quantity_kg_ha = zincKg, rule_id = "AMEND-ZN-NFDC" });
        }

        if (s.IronMgKg.HasValue && s.IronMgKg < 4.5)
        {
            ironKg = 5.0;
            amendments.Add(new { material = "Ferrous Sulfate Foliar Spray (0.5% FeSO4) / Fe-EDDHA Chelate", dosage = "0.5% FeSO4 foliar spray (2.5 kg/ha in 500 L water x 2 sprays @ 14-day interval = 5.0 kg/ha)", quantity_kg_ha = ironKg, rule_id = "AMEND-FE-NFDC" });
        }

        if (s.BoronMgKg.HasValue && s.BoronMgKg < 0.5)
        {
            boraxKg = 9.0;
            amendments.Add(new { material = "Agricultural Borax (Na2B4O7·10H2O, 11% B)", dosage = "9.0 kg/ha (~1.0 kg elemental B/ha) uniform basal incorporation — confirm local rate with soil lab; narrow toxicity window", quantity_kg_ha = boraxKg, rule_id = "AMEND-B-NFDC" });
        }
        else if (s.BoronMgKg is > 2.0)
        {
            amendments.Add(new { material = "Boron Toxicity Reclamation — ZERO Boron Fertilizer + Low-B Leaching", dosage = "0 kg/ha Borax; leach root zone with low-Boron water (<0.7 mg/L) and plant B-tolerant crops (barley, cotton, wheat)", quantity_kg_ha = 0.0, rule_id = "AMEND-B-LEACH" });
        }

        double waterGypsumT = 0;
        if (s.WaterRscMeqL is > 2.5 && s.Ph >= 5.5)
        {
            double excessRsc = s.WaterRscMeqL.Value - 1.25;
            double pureWaterGr = Math.Round(0.0861 * excessRsc * 5.0, 2);
            waterGypsumT = Math.Round(pureWaterGr / 0.75, 2);
            amendments.Add(new
            {
                material = "Watercourse Gypsum Bed / Tubewell RSC Neutralizer (CaSO4·2H2O, 75% purity)",
                dosage = $"{pureWaterGr} t/ha pure ({waterGypsumT} t/ha @ 75% purity) per 500 mm seasonal tubewell irrigation",
                pure_gypsum_t_ha = pureWaterGr,
                commercial_gypsum_75pct_t_ha = waterGypsumT,
                quantity_kg_ha = Math.Round(waterGypsumT * 1000.0, 0),
                rule_id = "AMEND-GYPSUM-WATER"
            });
        }

        double fertCostUsd =
            ureaKg * 0.34 + dapKg * 0.86 + mopKg * 0.72 +
            (limeT * 1000.0) * 0.055 + ((gypsumT + waterGypsumT) * 1000.0) * 0.032 +
            (compostT * 1000.0) * 0.025 + zincKg * 2.40 + ironKg * 1.60 + boraxKg * 2.10;

        if (!includeTracePayload)
            return new PrescriptionResult(ureaKg, dapKg, mopKg, nFromDap, Math.Round(fertCostUsd, 2), amendments, null!);

        var texNorm = (s.SoilTexture ?? "loamy").Trim().ToLowerInvariant();
        string[] schedule = (texNorm.Contains("sand") || s.CecCmolKg is < 10.0)
            ? [
                $"Sandy / Low-CEC Split Schedule (FAO Bull. 16): Basal 100% DAP ({dapKg} kg/ha) + 50% MOP ({Math.Round(mopKg * 0.5, 1)} kg/ha) + 25% Urea ({Math.Round(ureaKg * 0.25, 1)} kg/ha).",
                $"3 Frequent Top-Dresses (20, 40, 60 DAS): Apply 25% Urea ({Math.Round(ureaKg * 0.25, 1)} kg/ha) each split to prevent leaching.",
                "Irrigation (Sandy Soil): Use frequent, light irrigations to retain mobile nutrients in the root zone."
            ]
            : texNorm.Contains("clay")
                ? [
                    $"Clay Soil Schedule (FAO-56): Basal 100% DAP ({dapKg} kg/ha) + 100% MOP ({mopKg} kg/ha) + 45% Urea ({Math.Round(ureaKg * 0.45, 1)} kg/ha).",
                    $"1st Top-Dress (25–30 DAS): 30% Urea ({Math.Round(ureaKg * 0.30, 1)} kg/ha) after excess surface water drains.",
                    $"2nd Top-Dress (50–55 DAS): 25% Urea ({Math.Round(ureaKg * 0.25, 1)} kg/ha); maintain surface/subsurface drainage."
                ]
                : [
                    $"Basal (at sowing): 100% DAP ({dapKg} kg/ha) + 100% MOP ({mopKg} kg/ha) + 33% Urea ({Math.Round(ureaKg / 3.0, 1)} kg/ha).",
                    $"1st Top-Dress (25–30 DAS): 33% Urea ({Math.Round(ureaKg / 3.0, 1)} kg/ha) after irrigation.",
                    $"2nd Top-Dress (50–55 DAS): 34% Urea ({Math.Round(ureaKg * 0.34, 1)} kg/ha)."
                ];

        var formulaTransparency = new
        {
            p_method_basis = (s.PhosphorusMethod ?? "").Contains("ab-dtpa", StringComparison.OrdinalIgnoreCase) ? "AB-DTPA (1.60x soil-P credit)" : "Olsen / Standard (1.15x soil-P credit)",
            dap_formula = $"DAP (18-46-0) = max(0, {bench.P2O5Req} - {s.Phosphorus} * {pMult}) / 0.46 = {dapKg} kg/ha (credits {nFromDap} kg N/ha)",
            urea_formula = $"Urea (46-0-0) = max(0, ({bench.NReq} - {s.Nitrogen} * 0.65) - {nFromDap} [DAP N] - {nFromOc} [OC>1% N]) / 0.46 = {ureaKg} kg/ha",
            mop_formula = $"MOP (0-0-60) = max(0, {bench.K2OReq} - {s.Potassium} * 0.90) / 0.60 = {mopKg} kg/ha",
            gypsum_formula = gypsumFormulaNote,
            lime_formula = limeFormulaNote,
            calcareous_p_fixation_note = (s.Ph >= 7.8 || s.CaCo3Pct is >= 5.0)
                ? $"Calcareous/alkaline soil (pH {s.Ph:F2}, CaCO3 {s.CaCo3Pct}%): broadcast P experiences rapid Ca-phosphate fixation (recovery ~15–25%); band-place DAP 5 cm beside/below seed furrow."
                : "Standard soil-P availability regime; incorporate DAP basally at sowing.",
            lime_buffer_caveat = s.Ph < 5.5
                ? "Provisional lime rate pending laboratory SMP/Sikora buffer pH test (soil texture & CEC govern buffering capacity)."
                : null
        };

        var obj = new
        {
            rule_engine_version = RuleEngineVersion,
            table_version = PriceTableVersion,
            target_crop = targetCrop.ToLowerInvariant(),
            nutrient_balance_kg_ha = new
            {
                crop_target_n = bench.NReq,
                crop_target_p2o5 = bench.P2O5Req,
                crop_target_k2o = bench.K2OReq,
                n_credited_from_dap_18pct = nFromDap,
                n_mineralized_from_oc = nFromOc,
                net_n_gap_for_urea = Math.Round(netNGap, 1),
                p2o5_gap = Math.Round(p2o5Gap, 1),
                k2o_gap = Math.Round(k2oGap, 1)
            },
            commercial_fertilizers_kg_ha = new { urea_46_0_0 = ureaKg, dap_18_46_0 = dapKg, mop_0_0_60 = mopKg },
            soil_amendments = amendments,
            formula_transparency = formulaTransparency,
            estimated_fertilizer_and_amendment_cost_usd_ha = Math.Round(fertCostUsd, 2),
            application_schedule = schedule,
            soil_constraints = diag.Payload
        };

        return new PrescriptionResult(ureaKg, dapKg, mopKg, nFromDap, Math.Round(fertCostUsd, 2), amendments, obj);
    }

    public static object CalculateHonestFarmRoi(
        AnalyzeSoilRequest s,
        List<AiCropCandidate> topCrops,
        ConstraintSummary diag,
        string currency,
        bool isOod)
    {
        var cur = currency.Equals("USD", StringComparison.OrdinalIgnoreCase) ? "USD" : "PKR";
        var fx = cur == "USD" ? 1.0 : UsdToPkr;
        var sym = cur == "USD" ? "$" : "PKR";
        bool severe = s.Ph < 4.5 || s.Ph > 9.5 || s.Ec >= 12.0;
        bool provisional = isOod || severe;

        var rows = new List<Dictionary<string, object>>();
        foreach (var cand in topCrops.Take(3))
        {
            var cropKey = cand.Crop.ToLowerInvariant();
            var rx = CalculatePrescription(s, cropKey, diag, includeTracePayload: false);
            if (!Benchmarks.TryGetValue(cropKey, out var bench))
            {
                rows.Add(new Dictionary<string, object>
                {
                    ["crop"] = cropKey,
                    ["ml_suitability_pct"] = Math.Round(cand.Confidence * 100.0, 1),
                    ["estimate_status"] = "INCOMPLETE_MISSING_COST_BENCHMARK",
                    ["warning"] = $"No verified NFDC/PARC cost benchmark exists for '{cropKey}'. Net profit withheld."
                });
                continue;
            }

            double stress = 1.0;
            if (s.Ph < bench.PhMin) stress *= Math.Max(0.35, 1.0 - (bench.PhMin - s.Ph) * 0.22);
            else if (s.Ph > bench.PhMax) stress *= Math.Max(0.45, 1.0 - (s.Ph - bench.PhMax) * 0.18);
            if (s.Ec > bench.EcMax) stress *= Math.Max(0.25, 1.0 - (s.Ec - bench.EcMax) * 0.10);

            double expYield = Math.Round(bench.YieldTHa * stress, 2);
            double pricePerT = Math.Round(bench.PriceUsdT * fx, 0);

            double seedCost = Math.Round(bench.SeedUsdHa * fx, 0);
            double fertAmendCost = Math.Round(rx.FertAndAmendCostUsdHa * fx, 0);
            double irrigCost = Math.Round(bench.IrrigUsdHa * fx, 0);
            double labourMachCost = Math.Round(bench.LabourMachUsdHa * fx, 0);
            double prepTransCost = Math.Round(bench.PrepTransUsdHa * fx, 0);
            double totalCost = Math.Round(seedCost + fertAmendCost + irrigCost + labourMachCost + prepTransCost, 0);

            double grossRev = Math.Round(expYield * pricePerT, 0);
            double netProfit = Math.Round(grossRev - totalCost, 0);
            double roiPct = totalCost > 0 ? Math.Round((netProfit / totalCost) * 100.0, 1) : 0.0;
            double netMarginPct = grossRev > 0 ? Math.Round((netProfit / grossRev) * 100.0, 1) : 0.0;
            double bcr = totalCost > 0 ? Math.Round(grossRev / totalCost, 2) : 0.0;

            double worstProfit = Math.Round((expYield * 0.75) * (pricePerT * 0.90) - totalCost, 0);
            double bestProfit = Math.Round((expYield * 1.15) * (pricePerT * 1.08) - totalCost, 0);
            double breakEvenYield = pricePerT > 0 ? Math.Round(totalCost / pricePerT, 2) : 0.0;
            double breakEvenPrice = expYield > 0 ? Math.Round(totalCost / expYield, 0) : 0.0;

            rows.Add(new Dictionary<string, object>
            {
                ["crop"] = cropKey,
                ["ml_suitability_pct"] = Math.Round(cand.Confidence * 100.0, 1),
                ["estimate_status"] = provisional ? "PROVISIONAL_OOD_OR_EXTREME_STRESS" : "COMPLETE_REFERENCE_BENCHMARK",
                ["agronomic_yield_factor"] = Math.Round(stress, 2),
                ["expected_yield_tons_ha"] = expYield,
                ["farm_gate_price_per_t"] = pricePerT,
                ["gross_revenue"] = grossRev,
                ["fertilizer_and_amendment_cost"] = fertAmendCost,
                ["total_production_cost"] = totalCost,
                ["cost_breakdown"] = new
                {
                    seed = seedCost,
                    fertilizer_and_amendments = fertAmendCost,
                    irrigation_and_energy = irrigCost,
                    labour_and_machinery = labourMachCost,
                    land_prep_and_transport = prepTransCost
                },
                ["expected_net_profit"] = netProfit,
                ["benefit_cost_ratio"] = bcr,
                ["roi_pct"] = roiPct,
                ["net_margin_pct"] = netMarginPct,
                ["scenarios"] = new
                {
                    worst_case_net_profit = worstProfit,
                    expected_net_profit = netProfit,
                    best_case_net_profit = bestProfit
                },
                ["break_even_yield_t_ha"] = breakEvenYield,
                ["break_even_price_per_t"] = breakEvenPrice,
                ["urea_kg_ha"] = rx.UreaKgHa,
                ["dap_kg_ha"] = rx.DapKgHa,
                ["mop_kg_ha"] = rx.MopKgHa,
                ["currency"] = cur
            });
        }

        var ordered = rows
            .OrderByDescending(r => r.TryGetValue("expected_net_profit", out var np) ? Convert.ToDouble(np) : double.MinValue)
            .ToList();
        for (int i = 0; i < ordered.Count; i++) ordered[i]["economic_rank"] = i + 1;

        return new
        {
            currency = cur,
            symbol = sym,
            exchange_rate_pkr_per_usd = UsdToPkr,
            price_table_version = PriceTableVersion,
            disclaimer = PriceTableDisclaimer,
            is_provisional = provisional,
            provisional_reason = provisional
                ? "Sample is Out-of-Distribution or exhibits critical unreclaimed toxicity (pH < 4.5 / > 9.5 or EC >= 12 dS/m). Economic projections are provisional pending reclamation and expert sign-off."
                : null,
            most_profitable_crop = ordered.FirstOrDefault()?.GetValueOrDefault("crop"),
            crops = ordered
        };
    }

    /// <summary>
    /// Honest image quality inspection + laboratory cross-check when FastAPI spectral CV is offline.
    /// Never returns misleading unvalidated deficiency diagnoses.
    /// </summary>
    public static object InspectImageQualityAndLabCrossCheck(
        byte[] bytes, string sampleType, double nitrogen, double ph, double ec, double organicCarbon)
    {
        string format = "Unknown";
        int width = 0, height = 0;
        var issues = new List<string>();

        if (bytes.Length >= 24 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
        {
            format = "PNG";
            width = (bytes[16] << 24) | (bytes[17] << 16) | (bytes[18] << 8) | bytes[19];
            height = (bytes[20] << 24) | (bytes[21] << 16) | (bytes[22] << 8) | bytes[23];
        }
        else if (bytes.Length >= 4 && bytes[0] == 0xFF && bytes[1] == 0xD8)
        {
            format = "JPEG";
            int idx = 2;
            while (idx + 9 < bytes.Length)
            {
                if (bytes[idx] != 0xFF) break;
                byte marker = bytes[idx + 1];
                int segLen = (bytes[idx + 2] << 8) | bytes[idx + 3];
                if (marker is 0xC0 or 0xC1 or 0xC2 && idx + 8 < bytes.Length)
                {
                    height = (bytes[idx + 5] << 8) | bytes[idx + 6];
                    width = (bytes[idx + 7] << 8) | bytes[idx + 8];
                    break;
                }
                if (segLen < 2) break;
                idx += 2 + segLen;
            }
        }
        else if (bytes.Length >= 12 && bytes[0] == 'R' && bytes[1] == 'I' && bytes[8] == 'W' && bytes[9] == 'E')
        {
            format = "WEBP";
        }
        else
        {
            issues.Add("Unrecognized image header; upload a standard JPEG, PNG, or WEBP photograph.");
        }

        if (bytes.Length < 4096) issues.Add("Very small file size (< 4 KB); image may lack sufficient visual detail.");
        if (width > 0 && height > 0 && Math.Min(width, height) < 128)
            issues.Add($"Low image resolution ({width}x{height} px); capture >= 512px in natural daylight.");

        var diag = ClassifySoilConstraints(new AnalyzeSoilRequest
        {
            Nitrogen = nitrogen, Phosphorus = 35, Potassium = 35,
            Temperature = 25, Humidity = 60, Ph = ph, Rainfall = 100,
            Ec = ec, OrganicCarbon = organicCarbon
        });

        var findingsEn = new List<string>
        {
            $"Image Quality Check: {format} ({(width > 0 ? $"{width}x{height} px, " : "")}{bytes.Length / 1024.0:F1} KB) — {(issues.Count == 0 ? "Passed basic quality checks" : string.Join(" ", issues))}.",
            $"Lab Chemistry Cross-Check ({RuleEngineVersion}): {diag.PrimaryConstraintClass} (pH {ph:F2}, EC {ec:F2} dS/m, N {nitrogen:F0} kg/ha, OC {organicCarbon:F2}%).",
            "Pixel-level RGB/HSV spectral indices require the TerraMind.AI Python vision service; color screening alone is experimental and never replaces DTPA/lab chemistry."
        };
        var findingsUr = new List<string>
        {
            $"تصویر کا معیار: {format} ({bytes.Length / 1024.0:F1} KB) — {(issues.Count == 0 ? "بنیادی معیار درست ہے" : "تصویر کا معیار بہتر بنائیں")}۔",
            $"لیبارٹری کراس چیک: {diag.PrimaryConstraintClass} (pH {ph:F2}, EC {ec:F2} dS/m)۔",
            "رنگین تصویری اسکریننگ تجرباتی ہے اور لیبارٹری ٹیسٹ کا متبادل نہیں۔"
        };

        return new
        {
            engine_mode = "image_quality_and_lab_crosscheck_experimental",
            is_experimental = true,
            validation_status = "EXPERIMENTAL_UNVALIDATED_SCREENING",
            scientific_disclaimer =
                "Experimental image quality & lab-chemistry cross-check — NOT a trained clinical plant-pathology model. " +
                "Confirm suspected micronutrient or salinity symptoms via certified laboratory testing.",
            image_quality = new
            {
                format,
                width_px = width,
                height_px = height,
                file_bytes = bytes.Length,
                passed = issues.Count == 0,
                issues
            },
            detected_subject = sampleType == "leaf" ? "Crop Leaf / Canopy Sample" : "Agricultural Soil Core Sample",
            visual_severity = diag.OverallRiskLevel,
            findings_en = findingsEn,
            findings_ur = findingsUr,
            soil_constraints = diag.Payload
        };
    }
}
