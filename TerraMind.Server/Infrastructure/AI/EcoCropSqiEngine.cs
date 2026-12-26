using TerraMind.Server.Application.DTOs;

namespace TerraMind.Server.Infrastructure.AI;

/// <summary>
/// C# mirror of TerraMind.AI/app/services/ecocrop_sqi_engine.py:
/// 1) USDA-NRCS Nonlinear Soil Quality Index (Andrews et al., 2004) with per-factor interpretability.
/// 2) FAO EcoCrop + Maas-Hoffman (1977) Mechanistic Crop Suitability Engine (26 crops, zero hardcoded if/else).
/// </summary>
public static class EcoCropSqiEngine
{
    private sealed record EcoCropSpec(
        string Crop,
        string[] Seasons,
        double EcT, double EcSlope,
        double PhAbsMin, double PhOptMin, double PhOptMax, double PhAbsMax,
        double TempAbsMin, double TempOptMin, double TempOptMax, double TempAbsMax,
        double RainAbsMin, double RainOptMin, double RainOptMax, double RainAbsMax,
        double NDem, double PDem, double KDem, double EspMax);

    private static readonly EcoCropSpec[] Registry =
    [
        new("barley",      ["Rabi"],            8.0,  5.0, 5.5, 6.3, 8.4, 9.5,  1.0, 12, 28.5, 36,  10,  20,  700, 1200,  85, 40,  35, 45),
        new("wheat",       ["Rabi"],            6.0,  7.1, 5.0, 6.0, 8.2, 9.3,  1.5, 12, 27, 35,  10,  20,  750, 1300,  90, 45,  35, 35),
        new("mustard",     ["Rabi"],            4.5,  9.5, 5.2, 6.0, 8.2, 9.1,  1.5, 14, 27, 35,  12,  25,  650, 1150,  80, 40,  35, 24),
        new("chickpea",    ["Rabi"],            1.8, 14.0, 5.5, 6.3, 7.8, 8.5,  5.5, 15, 27, 35,  15,  35,  550,  950,  30, 50,  35, 10),
        new("lentil",      ["Rabi"],            1.7, 15.0, 5.5, 6.3, 7.8, 8.5,  4.5, 14, 26, 34,  15,  35,  500,  900,  25, 45,  30, 10),
        new("cotton",      ["Kharif"],          7.7,  5.2, 5.4, 6.2, 8.4, 9.5, 15, 22, 37, 46,  25,  60,  850, 1500, 110, 50,  45, 40),
        new("rice",        ["Kharif"],          3.0, 12.0, 4.2, 5.2, 8.2, 9.6, 18, 22, 35, 42,  70, 115, 2200, 3800, 110, 50,  50, 25),
        new("sorghum",     ["Kharif"],          6.8, 16.0, 5.2, 6.0, 8.2, 9.0, 15, 24, 38, 46,  10,  25,  800, 1500,  80, 40,  35, 28),
        new("millet",      ["Kharif"],          6.0, 11.0, 5.2, 6.0, 8.3, 9.1, 16, 26, 40, 47,   5,  15,  600, 1100,  60, 30,  25, 25),
        new("guar",        ["Kharif", "Zaid"],  8.8, 17.0, 5.6, 6.4, 8.4, 9.2, 18, 26, 40, 47,   5,  12,  500,  950,  20, 35,  25, 25),
        new("maize",       ["Kharif"],          1.7, 12.0, 4.6, 5.5, 7.6, 8.5, 14.5, 20, 32, 40,  40,  75, 1200, 2200, 120, 55,  45, 14),
        new("sugarcane",   ["Kharif"],          1.7,  5.9, 5.0, 5.8, 7.8, 8.7, 15, 24, 36, 43,  70, 130, 1800, 3200, 150, 70,  80, 18),
        new("jute",        ["Kharif"],          2.2, 11.0, 4.8, 5.6, 7.6, 8.3, 20, 25, 35, 42, 140,  200, 2200, 3500,  80, 40,  40, 15),
        new("pigeonpeas",  ["Kharif"],          2.0, 11.5, 4.8, 5.5, 7.6, 8.4, 14, 22, 35, 44,  30,  75, 1100, 2000,  25, 50,  30, 11),
        new("blackgram",   ["Kharif", "Zaid"],  1.8, 13.0, 5.2, 6.0, 7.6, 8.4, 15, 24, 35, 43,  28,  55,  900, 1700,  25, 45,  30, 10),
        new("mungbean",    ["Kharif", "Zaid"],  1.8, 14.0, 5.4, 6.2, 7.6, 8.4, 16, 25, 36, 44,  22,  45,  850, 1600,  25, 45,  30, 10),
        new("kidneybeans", ["Kharif"],          1.0, 19.0, 5.0, 5.6, 7.0, 8.0, 10, 17, 27, 35,  45,  80, 1000, 1800,  35, 55,  35,  9),
        new("mothbeans",   ["Zaid"],            3.5,  9.0, 5.2, 6.0, 8.2, 9.0, 18, 26, 38, 46,  15,  35,   95,  250,  20, 35,  25, 20),
        new("watermelon",  ["Zaid"],            2.2, 11.0, 5.2, 6.0, 7.5, 8.3, 16, 24, 34, 42,  20,  40,   95,  240,  95, 45,  65, 15),
        new("muskmelon",   ["Zaid"],            2.2, 10.5, 5.4, 6.0, 7.6, 8.4, 16, 24, 35, 43,  15,  30,   85,  220,  90, 45,  60, 15),
        new("pomegranate", ["Perennial"],       4.5,  8.0, 5.2, 6.0, 8.2, 9.0,  8, 18, 34, 44,  25,  70,  150,  350,  60, 35,  60, 22),
        new("banana",      ["Perennial"],       1.5, 14.0, 4.2, 5.0, 7.4, 8.2, 15, 24, 33, 40,  70, 120, 2200, 3800, 140, 65, 120, 12),
        new("mango",       ["Perennial"],       2.0, 12.0, 4.4, 5.2, 7.6, 8.5, 12, 24, 36, 45,  40,  85, 2000, 3500,  80, 40,  75, 15),
        new("grapes",      ["Perennial"],       2.5,  9.6, 5.2, 6.0, 7.6, 8.5,  6, 16, 30, 40,  30,  60,  900, 1600,  70, 60, 100, 18),
        new("apple",       ["Perennial"],       1.7, 13.0, 5.0, 5.8, 7.0, 7.8,  2, 12, 24, 32,  50,  95, 1100, 1800,  75, 50,  90, 10),
        new("orange",      ["Perennial"],       1.7, 16.0, 5.2, 6.0, 7.5, 8.3,  8, 16, 30, 40,  50,  90, 1600, 2600,  85, 45,  75, 12),
        new("papaya",      ["Perennial"],       2.0, 12.0, 5.2, 6.0, 7.2, 8.0, 15, 24, 35, 42,  60, 110, 2200, 3600, 110, 55,  95, 12),
        new("coconut",     ["Perennial"],       4.0,  7.5, 4.5, 5.0, 7.8, 8.6, 20, 25, 34, 41, 140, 220, 2500, 4200,  80, 40,  95, 22),
        new("coffee",      ["Perennial"],       1.2, 18.0, 4.4, 5.0, 6.5, 7.0, 14, 18, 27, 31, 160, 240, 2400, 3600, 100, 40,  80, 10),
        new("soybean",     ["Kharif"],          5.0, 20.0, 4.5, 5.5, 7.2, 8.2, 12, 20, 30, 38, 150, 220, 1350, 2000,  35, 60,  70, 15),
        new("canola",      ["Rabi"],            6.5, 13.0, 5.2, 5.8, 7.8, 8.6,  2, 11, 22, 29,  45,  75,  850, 1400, 105, 45,  45, 22),
        new("sunflower",   ["Rabi", "Kharif"],  4.8,  5.0, 5.2, 6.0, 7.8, 8.6,  8, 17, 28, 36, 180, 350,  650, 1100,  90, 45,  60, 20),
        new("date_palm",   ["Perennial"],       4.0,  3.6, 5.5, 6.8, 8.5, 9.5, 15, 25, 42, 50,  10,  20,  350,  700,  90, 40, 110, 40),
        new("cassava",     ["Kharif", "Perennial"], 1.5, 14.0, 4.2, 4.8, 6.8, 7.8, 16, 24, 32, 38, 140, 210, 2200, 3500, 65, 30, 95, 10),
        new("rye",         ["Rabi"],           11.4, 10.8, 4.0, 4.5, 7.0, 8.0, -2,  8, 18, 26, 250, 450,  950, 1500,  75, 35,  40, 35),
        new("oats",        ["Rabi"],            5.0,  7.0, 4.2, 4.7, 7.0, 8.0,  0,  9, 19, 27, 300, 500, 1000, 1600,  80, 35,  45, 30),
        new("potato",      ["Rabi"],            1.7, 12.0, 4.2, 4.8, 6.5, 7.6,  5, 11, 21, 27, 250, 450,  950, 1500, 130, 70, 130, 12),
        new("cowpea",      ["Kharif"],          4.9, 12.0, 4.5, 5.2, 7.2, 8.2, 16, 22, 33, 40, 180, 320, 1500, 2200,  25, 40,  45, 14),
        new("faba_bean",   ["Rabi"],            1.6,  9.6, 5.0, 6.0, 7.8, 8.5,  3, 12, 22, 29, 200, 400,  950, 1400,  25, 50,  50, 14),
        new("sugar_beet",  ["Rabi"],            7.0,  5.9, 5.8, 6.5, 8.0, 8.8,  4, 14, 26, 33,  85, 180,  800, 1200, 125, 60, 110, 40),
        new("tea",         ["Perennial", "Kharif"], 1.2, 16.0, 3.8, 4.2, 5.6, 6.3, 12, 18, 29, 34, 150, 220, 2600, 4000, 110, 35,  70,  8),
        new("pineapple",   ["Perennial", "Kharif"], 1.5, 14.0, 3.8, 4.2, 5.8, 6.6, 16, 22, 32, 37, 140, 220, 2200, 3500, 110, 40, 130, 10),
        new("oil_palm",    ["Perennial"],       2.5, 12.0, 4.0, 4.5, 6.5, 7.4, 20, 25, 33, 38, 160, 240, 2800, 4200, 120, 45, 150, 12),
        new("rubber",      ["Perennial"],       1.5, 15.0, 4.0, 4.4, 6.2, 7.0, 18, 24, 32, 37, 160, 240, 2800, 4200,  80, 35,  80, 10),
        new("groundnut",   ["Kharif"],          3.2, 29.0, 4.8, 5.3, 7.4, 8.2, 16, 24, 33, 40,  90, 180, 1200, 1900,  25, 45,  45, 12),
    ];

    private static double Trapezoid(double x, double absMin, double optMin, double optMax, double absMax)
    {
        if (x >= optMin && x <= optMax) return 1.0;
        if (x < optMin)
        {
            if (x <= absMin)
            {
                double span = Math.Max(1.0, optMin - absMin);
                return Math.Max(0.002, 0.04 * Math.Exp(-1.8 * (absMin - x) / span));
            }
            return 0.04 + 0.96 * ((x - absMin) / Math.Max(1e-6, optMin - absMin));
        }
        if (x >= absMax)
        {
            double span = Math.Max(1.0, absMax - optMax);
            return Math.Max(0.002, 0.04 * Math.Exp(-1.8 * (x - absMax) / span));
        }
        return 0.04 + 0.96 * ((absMax - x) / Math.Max(1e-6, absMax - optMax));
    }

    public static (double OverallSqi, bool HasNutrientDeficiency, object Breakdown) ComputeSoilQualityIndex(AnalyzeSoilRequest s, string? diagnosticState = null)
    {
        double phDev = Math.Max(0.0, Math.Abs(s.Ph - 6.8) - 0.5);
        double phScore = 100.0 / (1.0 + Math.Pow(phDev / 1.45, 2.2));

        double salScore = 100.0 / (1.0 + Math.Pow(Math.Max(0.0, s.Ec) / 4.2, 2.15));

        double sodScore;
        string sodBasis;
        if (s.EspPct.HasValue || s.Sar.HasValue)
        {
            double espS = s.EspPct.HasValue ? 100.0 / (1.0 + Math.Pow(Math.Max(0.0, s.EspPct.Value) / 14.0, 2.4)) : 100.0;
            double sarS = s.Sar.HasValue ? 100.0 / (1.0 + Math.Pow(Math.Max(0.0, s.Sar.Value) / 12.5, 2.4)) : 100.0;
            sodScore = Math.Min(espS, sarS);
            sodBasis = "Measured SAR/ESP";
        }
        else if (s.Ph >= 8.5)
        {
            sodScore = 52.0;
            sodBasis = "Unmeasured (Alkaline pH >= 8.5 uncertainty penalty)";
        }
        else
        {
            sodScore = 88.0;
            sodBasis = "Unmeasured (SAR/ESP not provided)";
        }

        double oc = Math.Max(0.0, s.OrganicCarbon);
        double ocScore = Math.Min(100.0, 100.0 * (oc / (oc + 0.38)) / 0.78);

        double nS = Math.Min(100.0, 100.0 * (Math.Max(0.0, s.Nitrogen) / (Math.Max(0.0, s.Nitrogen) + 38.0)) / 0.72);
        double pS = Math.Min(100.0, 100.0 * (Math.Max(0.0, s.Phosphorus) / (Math.Max(0.0, s.Phosphorus) + 18.0)) / 0.72);
        double kS = Math.Min(100.0, 100.0 * (Math.Max(0.0, s.Potassium) / (Math.Max(0.0, s.Potassium) + 22.0)) / 0.72);
        double nutScore = 0.42 * nS + 0.32 * pS + 0.26 * kS;

        var nutrientDeficiencies = new List<string>();
        double microMin = 100.0;
        if (s.Phosphorus < 20.0) nutrientDeficiencies.Add($"Phosphorus deficient ({s.Phosphorus:F1} kg/ha)");
        if (s.Potassium < 30.0) nutrientDeficiencies.Add($"Potassium deficient ({s.Potassium:F1} kg/ha)");
        if (s.ZincMgKg is < 0.6)
        {
            nutrientDeficiencies.Add($"Zinc deficient ({s.ZincMgKg:F2} mg/kg < 0.6 NFDC critical)");
            microMin = Math.Min(microMin, Math.Max(28.0, 100.0 * (s.ZincMgKg.Value / 0.6) * 0.68));
        }
        if (s.IronMgKg is < 4.5)
        {
            nutrientDeficiencies.Add($"Iron deficient ({s.IronMgKg:F2} mg/kg < 4.5 NFDC critical)");
            microMin = Math.Min(microMin, Math.Max(32.0, 100.0 * (s.IronMgKg.Value / 4.5) * 0.70));
        }
        if (s.BoronMgKg is < 0.5)
        {
            nutrientDeficiencies.Add($"Boron deficient ({s.BoronMgKg:F2} mg/kg < 0.5 critical)");
            microMin = Math.Min(microMin, Math.Max(35.0, 100.0 * (s.BoronMgKg.Value / 0.5) * 0.72));
        }

        double gMean =
            Math.Pow(Math.Max(1.0, phScore), 0.24)
            * Math.Pow(Math.Max(1.0, salScore), 0.26)
            * Math.Pow(Math.Max(1.0, sodScore), 0.16)
            * Math.Pow(Math.Max(1.0, ocScore), 0.14)
            * Math.Pow(Math.Max(1.0, nutScore), 0.20);
        var pairs = new List<(string Name, double Val)>
        {
            ("Soil Reaction (pH)", phScore),
            ("Salinity (EC)", salScore),
            ("Sodicity (SAR/ESP)", sodScore),
            ("Organic Carbon", ocScore),
            ("NPK Sufficiency", nutScore)
        };
        if (s.Potassium < 30.0) pairs.Add(("Potassium (K) Deficiency", kS));
        if (s.Phosphorus < 20.0) pairs.Add(("Phosphorus (P) Deficiency", pS));
        if (microMin < 100.0)
        {
            string microLbl = s.ZincMgKg is < 0.6 ? "Zinc (DTPA-Zn) Deficiency" : (s.IronMgKg is < 4.5 ? "Iron (DTPA-Fe) Deficiency" : "Boron (B) Deficiency");
            pairs.Add((microLbl, microMin));
        }
        if (s.BoronMgKg is > 2.0)
        {
            double bToxScore = Math.Max(12.0, 100.0 / (1.0 + Math.Pow((s.BoronMgKg.Value - 1.5) / 1.8, 2.2)));
            pairs.Add(($"Boron Toxicity (B={s.BoronMgKg.Value:F1} mg/kg)", bToxScore));
            microMin = Math.Min(microMin, bToxScore);
        }
        if (s.WaterEcDsM is > 3.0 || s.WaterRscMeqL is > 2.5 || s.WaterSar is > 10.0)
        {
            double wqMin = 100.0;
            if (s.WaterEcDsM is > 3.0)
                wqMin = Math.Min(wqMin, Math.Max(12.0, 100.0 / (1.0 + Math.Pow(s.WaterEcDsM.Value / 3.2, 2.1))));
            if (s.WaterRscMeqL is > 2.5)
                wqMin = Math.Min(wqMin, Math.Max(14.0, 100.0 / (1.0 + Math.Pow(s.WaterRscMeqL.Value / 3.2, 2.0))));
            if (s.WaterSar is > 10.0)
                wqMin = Math.Min(wqMin, Math.Max(16.0, 100.0 / (1.0 + Math.Pow(s.WaterSar.Value / 11.0, 2.0))));
            pairs.Add(("Irrigation Water Hazard (ECw/RSC/SARw)", wqMin));
        }
        if (s.Temperature >= 44.0)
        {
            double heatScore = Math.Max(10.0, 100.0 / (1.0 + Math.Pow((s.Temperature - 38.0) / 3.5, 2.5)));
            pairs.Add(($"Extreme Lethal Heat ({s.Temperature:F1}°C)", heatScore));
        }
        var limiting = pairs.OrderBy(p => p.Val).First();
        string limitingSeverity = limiting.Val >= 85.0 ? "None (Optimal)" : (limiting.Val >= 70.0 ? "Mild" : (limiting.Val >= 50.0 ? "Moderate" : "Severe"));
        double rawSqi = Math.Round(Math.Clamp(0.55 * gMean + 0.45 * limiting.Val, 1.0, 99.5), 1);

        // Diagnostic Severity Consistency Compression (smooth, strictly monotonic — NEVER flat plateaus!)
        double overall = rawSqi;
        bool severityCapApplied = false;
        string? severityCapReason = null;
        if (string.Equals(diagnosticState, "OUT_OF_DOMAIN", StringComparison.OrdinalIgnoreCase) && rawSqi > 32.0)
        {
            double excess = rawSqi - 32.0;
            overall = Math.Round(32.0 + 7.0 * (excess / (excess + 18.0)), 1);
            severityCapApplied = true;
            severityCapReason = "Smoothly compressed below 39.0 for mathematical consistency with OUT_OF_DOMAIN diagnostic gate";
        }
        else if (string.Equals(diagnosticState, "SEVERE", StringComparison.OrdinalIgnoreCase) && rawSqi > 42.0)
        {
            double excess = rawSqi - 42.0;
            overall = Math.Round(42.0 + 7.0 * (excess / (excess + 18.0)), 1);
            severityCapApplied = true;
            severityCapReason = "Smoothly compressed below 49.0 for mathematical consistency with SEVERE soil hazard state";
        }

        var breakdown = new
        {
            method = "USDA-NRCS Nonlinear Soil Quality Index (Andrews et al., 2004)",
            overall_sqi = overall,
            raw_sqi = rawSqi,
            severity_cap_applied = severityCapApplied,
            severity_cap_reason = severityCapReason,
            limiting_factor = limiting.Name,
            limiting_factor_score = Math.Round(limiting.Val, 1),
            limiting_factor_severity = limitingSeverity,
            has_material_limitation = limiting.Val < 85.0,
            has_nutrient_deficiency = nutrientDeficiencies.Count > 0,
            nutrient_deficiencies = nutrientDeficiencies,
            components = new
            {
                ph_score = Math.Round(phScore, 1),
                salinity_score = Math.Round(salScore, 1),
                sodicity_score = Math.Round(sodScore, 1),
                sodicity_basis = sodBasis,
                organic_carbon_score = Math.Round(ocScore, 1),
                nutrient_score = Math.Round(nutScore, 1),
                micronutrient_score = Math.Round(microMin, 1),
                n_adequacy = Math.Round(nS, 1),
                p_adequacy = Math.Round(pS, 1),
                k_adequacy = Math.Round(kS, 1)
            }
        };
        return (overall, nutrientDeficiencies.Count > 0, breakdown);
    }

    public const string CropKbVersion = "TM-CROP-KB-3.2.0";
    private static readonly Dictionary<string, double> BoronToleranceMgKg = new(StringComparer.OrdinalIgnoreCase)
    {
        ["barley"] = 6.0, ["cotton"] = 6.0,
        ["wheat"] = 4.0, ["sorghum"] = 4.0, ["millet"] = 4.0, ["guar"] = 4.0, ["sugarcane"] = 4.0,
        ["date_palm"] = 4.0, ["sugar_beet"] = 4.0, ["rye"] = 3.0, ["oats"] = 3.0,
        ["maize"] = 2.0, ["rice"] = 2.0, ["mustard"] = 2.0, ["canola"] = 2.0, ["sunflower"] = 2.0, ["faba_bean"] = 2.0,
        ["watermelon"] = 2.0, ["muskmelon"] = 2.0, ["mothbeans"] = 2.0, ["pomegranate"] = 2.0, ["jute"] = 2.0, ["coconut"] = 2.0,
        ["cassava"] = 1.5, ["potato"] = 1.5, ["cowpea"] = 1.5, ["groundnut"] = 1.5, ["oil_palm"] = 1.5, ["rubber"] = 1.5, ["pineapple"] = 1.5,
        ["soybean"] = 1.0, ["chickpea"] = 1.0, ["lentil"] = 1.0, ["mungbean"] = 1.0, ["blackgram"] = 1.0, ["tea"] = 1.0,
        ["pigeonpeas"] = 1.0, ["kidneybeans"] = 0.75, ["orange"] = 0.75, ["apple"] = 0.75,
        ["grapes"] = 0.75, ["banana"] = 1.0, ["mango"] = 1.0, ["papaya"] = 1.0, ["coffee"] = 1.0
    };
    private static readonly string[] HumidTokens = ["bengal", "bangladesh", "assam", "kerala", "kenya", "brazil", "colombia", "vietnam", "indonesia", "sri lanka", "tropical"];
    private static readonly Dictionary<string, EcoCropSpec[]> BySeason = BuildSeasonBuckets();

    private static Dictionary<string, EcoCropSpec[]> BuildSeasonBuckets()
    {
        var map = new Dictionary<string, EcoCropSpec[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var season in new[] { "Kharif", "Rabi", "Zaid", "Perennial" })
            map[season] = Registry.Where(c => c.Seasons.Any(ss => ss.Equals(season, StringComparison.OrdinalIgnoreCase))).ToArray();
        return map;
    }

    private static readonly Dictionary<string, int> MinRootDepthCm = new(StringComparer.OrdinalIgnoreCase)
    {
        ["barley"] = 35, ["wheat"] = 40, ["mustard"] = 30, ["chickpea"] = 35, ["lentil"] = 30,
        ["cotton"] = 60, ["rice"] = 20, ["maize"] = 45, ["sugarcane"] = 65, ["jute"] = 35,
        ["sorghum"] = 50, ["millet"] = 40, ["guar"] = 45,
        ["pigeonpeas"] = 50, ["blackgram"] = 25, ["mungbean"] = 25, ["kidneybeans"] = 30,
        ["mothbeans"] = 25, ["watermelon"] = 40, ["muskmelon"] = 35, ["pomegranate"] = 80,
        ["banana"] = 60, ["mango"] = 100, ["grapes"] = 80, ["apple"] = 90, ["orange"] = 90,
        ["papaya"] = 60, ["coconut"] = 90, ["coffee"] = 90,
        ["soybean"] = 45, ["canola"] = 40, ["sunflower"] = 60, ["date_palm"] = 120,
        ["cassava"] = 50, ["rye"] = 40, ["oats"] = 35, ["potato"] = 35,
        ["cowpea"] = 40, ["faba_bean"] = 45, ["sugar_beet"] = 55,
        ["tea"] = 90, ["pineapple"] = 35, ["oil_palm"] = 100, ["rubber"] = 120, ["groundnut"] = 40
    };

    public static List<AiCropCandidate> EvaluateEcoCropTop3(AnalyzeSoilRequest s, bool isProvisional) =>
        EvaluateEcoCropDetailed(s, isProvisional).TopCrops;

    public static (List<AiCropCandidate> TopCrops, object EvaluationSummary) EvaluateEcoCropDetailed(AnalyzeSoilRequest s, bool isProvisional)
    {
        var reqSeason = string.IsNullOrWhiteSpace(s.Season) ? "Kharif" : s.Season.Trim();
        var eligibleList = (BySeason.TryGetValue(reqSeason, out var bucket) && bucket.Length > 0 ? bucket : Registry).ToList();
        if (reqSeason.Equals("Kharif", StringComparison.OrdinalIgnoreCase) && s.Temperature <= 19.5)
        {
            var coolNames = new[] { "wheat", "barley", "canola", "oats", "rye", "faba_bean", "potato" };
            foreach (var cn in coolNames)
            {
                if (!eligibleList.Any(x => x.Crop.Equals(cn, StringComparison.OrdinalIgnoreCase)))
                {
                    var spec = Registry.FirstOrDefault(x => x.Crop.Equals(cn, StringComparison.OrdinalIgnoreCase));
                    if (spec is not null) eligibleList.Add(spec);
                }
            }
        }
        var eligible = eligibleList.ToArray();

        var excluded = new List<object>(4);

        // Stage 1A: Hydro-Climatic Agro-Ecological Filter (supports BOTH monthly & annual tropical rainfall via RH + rain physics!)
        double effHum = s.Humidity;
        bool isHumidMonsoonClimate = s.Temperature >= 22.0 && ((effHum >= 65.0 && s.Rainfall >= 900.0) || (effHum >= 76.0 && s.Rainfall >= 180.0));
        bool isTropicalCoffeeClimate = s.Temperature is >= 14.0 and <= 30.0 && s.Ph <= 6.8 && ((effHum >= 60.0 && s.Rainfall >= 1000.0) || (effHum >= 78.0 && s.Rainfall >= 220.0));
        bool isTropicalCassavaClimate = s.Temperature >= 20.0 && s.Ph <= 7.6 && (s.Rainfall >= 650.0 || (effHum >= 72.0 && s.Rainfall >= 180.0));
        bool isAcidTropicalPlantation = s.Temperature >= 18.0 && s.Ph <= 6.5 && ((effHum >= 65.0 && s.Rainfall >= 900.0) || (effHum >= 76.0 && s.Rainfall >= 180.0));
        bool isAridDateClimate = s.Temperature >= 22.0 && !(effHum >= 75.0 && s.Rainfall >= 300.0);
        bool isTemperateChillClimate = !(s.Temperature >= 26.0 && effHum >= 70.0);
        int aezEligibleCount = 0;
        foreach (var c in eligible)
        {
            bool drop = (c.Crop is ("jute" or "coconut") && !isHumidMonsoonClimate)
                || (c.Crop == "coffee" && !isTropicalCoffeeClimate)
                || (c.Crop == "cassava" && !isTropicalCassavaClimate)
                || (c.Crop is ("tea" or "pineapple" or "oil_palm" or "rubber") && !isAcidTropicalPlantation)
                || (c.Crop == "date_palm" && !isAridDateClimate)
                || (c.Crop == "apple" && !isTemperateChillClimate);
            if (!drop) aezEligibleCount++;
        }
        bool applyAezFilter = aezEligibleCount >= 2;
        int humidRemovedCount = 0;

        double? effEsp = s.EspPct;
        if (!effEsp.HasValue && s.Sar.HasValue)
        {
            double g = -0.0126 + 0.01475 * s.Sar.Value;
            effEsp = g > -0.95 ? Math.Clamp(100.0 * g / (1.0 + g), 0.0, 100.0) : 0.0;
        }
        else if (!effEsp.HasValue && s.Ph >= 8.5)
        {
            effEsp = Math.Min(22.0, (s.Ph - 8.0) * 16.0);
        }

        var texLow = (s.SoilTexture ?? "loamy").Trim().ToLowerInvariant();
        var irrLow = (s.IrrigationSource ?? "").Trim().ToLowerInvariant();
        double effEc = s.WaterEcDsM.HasValue ? Math.Max(s.Ec, 1.5 * s.WaterEcDsM.Value) : s.Ec;
        double effRain = irrLow is "canal" or "tubewell" or "conjunctive"
            ? Math.Max(s.Rainfall, s.Rainfall + 110.0)
            : irrLow is "drip" or "sprinkler"
                ? Math.Max(s.Rainfall, s.Rainfall + 95.0)
                : s.Rainfall;
        var scored = new List<(EcoCropSpec Spec, double Score, double Mech, bool Viable, double SSal, double SSod, double SBoron, double SRsc, double SPh, double STemp, double SRain, double STex, double SDepth, double SNpk)>(eligible.Length);
        foreach (var p in eligible)
        {
            if (applyAezFilter && p.Crop is ("jute" or "coconut") && !isHumidMonsoonClimate)
            {
                humidRemovedCount++;
                excluded.Add(new { crop = p.Crop, limiting_axis = "Hydro-Climatic AEZ", reason = $"Requires humid tropical/monsoon climate (T>=22°C with RH>=76% & rain>=180 mm/mo OR RH>=65% & rain>=900 mm/yr); observed RH={effHum:F0}%, rain={s.Rainfall:F0} mm, T={s.Temperature:F1}°C." });
                continue;
            }
            if (applyAezFilter && p.Crop == "coffee" && !isTropicalCoffeeClimate)
            {
                humidRemovedCount++;
                excluded.Add(new { crop = p.Crop, limiting_axis = "Hydro-Climatic AEZ", reason = $"Requires humid tropical highland/equatorial regime (14–30°C, pH<=6.8, humid rain); observed RH={effHum:F0}%, rain={s.Rainfall:F0} mm, T={s.Temperature:F1}°C, pH={s.Ph:F1}." });
                continue;
            }
            if (applyAezFilter && p.Crop == "cassava" && !isTropicalCassavaClimate)
            {
                humidRemovedCount++;
                excluded.Add(new { crop = p.Crop, limiting_axis = "Hydro-Climatic AEZ", reason = $"Requires warm tropical rainfed regime (T>=20°C, pH<=7.6, rain>=650 mm/yr or RH>=72% & rain>=180 mm/mo); observed RH={effHum:F0}%, rain={s.Rainfall:F0} mm, T={s.Temperature:F1}°C, pH={s.Ph:F1}." });
                continue;
            }
            if (applyAezFilter && p.Crop is ("tea" or "pineapple" or "oil_palm" or "rubber") && !isAcidTropicalPlantation)
            {
                humidRemovedCount++;
                excluded.Add(new { crop = p.Crop, limiting_axis = "Hydro-Climatic AEZ", reason = $"Requires humid acidic tropical plantation regime (T>=18°C, pH<=6.5, RH>=76% & rain>=180 mm/mo or >=900 mm/yr); observed RH={effHum:F0}%, rain={s.Rainfall:F0} mm, T={s.Temperature:F1}°C, pH={s.Ph:F1}." });
                continue;
            }
            if (applyAezFilter && p.Crop == "date_palm" && !isAridDateClimate)
            {
                humidRemovedCount++;
                excluded.Add(new { crop = p.Crop, limiting_axis = "Hydro-Climatic AEZ", reason = $"Requires warm arid/semi-arid oasis climate (T>=22°C, non-rainforest); observed T={s.Temperature:F1}°C, RH={effHum:F0}%, rain={s.Rainfall:F0} mm." });
                continue;
            }
            if (applyAezFilter && p.Crop == "apple" && !isTemperateChillClimate)
            {
                humidRemovedCount++;
                excluded.Add(new { crop = p.Crop, limiting_axis = "Hydro-Climatic AEZ", reason = $"Requires temperate winter chill hours (incompatible with humid tropical lowlands T>=26°C, RH>=70%); observed T={s.Temperature:F1}°C, RH={effHum:F0}%." });
                continue;
            }
            double sSal = effEc <= p.EcT
                ? 1.0
                : Math.Max(0.02, 1.0 - (p.EcSlope / 100.0) * (effEc - p.EcT));
            double salBuffer = effEc >= 4.0
                ? 1.0 + 0.08 * Math.Min(1.0, Math.Max(0.0, (p.EcT - 4.0) / 4.0))
                : 1.0;

            double sPh = Trapezoid(s.Ph, p.PhAbsMin, p.PhOptMin, p.PhOptMax, p.PhAbsMax);
            double sTemp = Trapezoid(s.Temperature, p.TempAbsMin, p.TempOptMin, p.TempOptMax, p.TempAbsMax);
            double sRain = Trapezoid(effRain, p.RainAbsMin, p.RainOptMin, p.RainOptMax, p.RainAbsMax);

            double nFit = Trapezoid(s.Nitrogen, 0.0, p.NDem * 0.65, p.NDem * 1.45, Math.Max(p.NDem * 2.6, 85.0));
            double pFit = Math.Min(1.0, (s.Phosphorus + 10.0) / (p.PDem + 10.0));
            double kFit = Math.Min(1.0, (s.Potassium + 10.0) / (p.KDem + 10.0));
            double sNpk = 0.50 * nFit + 0.28 * pFit + 0.22 * kFit;

            double sSod = (effEsp.HasValue && effEsp.Value > p.EspMax)
                ? Math.Max(0.01, Math.Exp(-0.14 * (effEsp.Value - p.EspMax)))
                : 1.0;

            double sTex = 1.0;
            if (p.Crop == "rice")
            {
                bool hasPaddyWater = s.Rainfall >= 1000.0 || irrLow is "canal" or "tubewell" or "conjunctive";
                sTex = (texLow.Contains("clay") || texLow.Contains("alluvial")) ? 1.06
                    : texLow.Contains("sand") ? 0.56 : 0.94;
                if (!hasPaddyWater && irrLow is "rainfed" or "drip" or "sprinkler")
                    sTex *= 0.52;
            }
            else if (p.Crop is ("sorghum" or "millet") && effHum >= 72.0 && s.Rainfall >= 150.0)
            {
                sTex = 0.84;
            }
            else if (p.Crop is not ("jute" or "sugarcane") && texLow.Contains("clay") && s.Rainfall >= 200.0)
            {
                sTex = 0.78;
            }

            double sDepth = 1.0;
            bool depthHardFail = false;
            int minRd = MinRootDepthCm.GetValueOrDefault(p.Crop, 35);
            if (s.SoilDepthCm is < 12.0)
            {
                if (minRd >= 60 && s.SoilDepthCm < 10.0) { sDepth = 0.35; depthHardFail = true; }
                else if (minRd >= 45) sDepth = 0.68;
                else if (minRd >= 30) sDepth = 0.85;
            }

            double bTol = BoronToleranceMgKg.GetValueOrDefault(p.Crop, 2.0);
            double sBoron = (s.BoronMgKg.HasValue && s.BoronMgKg.Value > bTol)
                ? Math.Max(0.04, Math.Exp(-0.55 * (s.BoronMgKg.Value - bTol)))
                : 1.0;

            double sRsc = (s.WaterRscMeqL is > 2.5)
                ? (s.WaterRscMeqL.Value > 5.0 ? 0.82 : 0.90)
                : 1.0;

            double sMechGeom = Math.Min(1.0,
                Math.Pow(sSal, 0.30)
                * Math.Pow(sPh, 0.18)
                * Math.Pow(sSod, 0.20)
                * Math.Pow(sTemp, 0.12)
                * Math.Pow(sRain, 0.12)
                * Math.Pow(sNpk, 0.08) * sTex * sDepth * sRsc);
            double thermalCeiling = sTemp < 0.04 ? sTemp * 2.5 : 1.0;
            double npkCeiling = sNpk < 0.55 ? (0.25 + 0.90 * sNpk) : 1.0;
            double aridCeiling = (effRain < 20.0 && irrLow is "" or "rainfed") ? 0.60 : 1.0;
            double sMech = Math.Min(sMechGeom, Math.Min(Math.Min(sSal, sSod), Math.Min(sBoron, Math.Min(thermalCeiling, Math.Min(npkCeiling, aridCeiling)))));

            bool frostOrHeatFail = sTemp < 0.039;
            bool boronHardFail = sBoron < 0.25;
            bool viable = !depthHardFail && !frostOrHeatFail && !boronHardFail && sSal >= 0.20 && sSod >= 0.25 && sMech >= 0.22;
            if (!viable)
            {
                string axis = depthHardFail ? "Rooting Depth"
                    : frostOrHeatFail ? "Thermal / Frost Stress"
                    : boronHardFail ? "Boron Toxicity (FAO-29)"
                    : (sSal < 0.20 ? "Salinity (ECe)" : (sSod < 0.25 ? "Sodicity (ESP)" : "Compound Biophysical Stress"));
                string reason = depthHardFail
                    ? $"Very shallow rooting depth ({s.SoilDepthCm:F0} cm) restricts deep-rooted crop (min {minRd} cm)."
                    : frostOrHeatFail
                        ? $"Extreme temperature ({s.Temperature:F1}°C) falls outside FAO EcoCrop survival envelope ({p.TempAbsMin}–{p.TempAbsMax}°C)."
                        : boronHardFail
                            ? $"Soil Boron ({s.BoronMgKg:F2} mg/kg) exceeds FAO-29 Table 16 tolerance ({bTol} mg/kg) for {p.Crop}."
                            : sSal < 0.20
                                ? $"Salinity ECe {s.Ec:F1} dS/m exceeds Maas-Hoffman threshold {p.EcT} dS/m (projected yield {sSal * 100:F0}% < 20% viable floor)."
                                : sSod < 0.25
                                    ? $"Sodicity (ESP ~{effEsp:F1}%) exceeds USDA Handbook 60 tolerance ({p.EspMax}%)."
                                    : $"Compound biophysical stress (suitability {sMech * 100:F0}% < 22% viable floor).";
                excluded.Add(new { crop = p.Crop, limiting_axis = axis, reason });
            }
            scored.Add((p, sMech * salBuffer, sMech, viable, sSal, sSod, sBoron, sRsc, sPh, sTemp, sRain, sTex, sDepth, sNpk));
        }

        // Defect C2 fix: sort strictly by displayed absolute suitability FIRST, breaking exact ties by Score -> guarantees #1 >= #2 >= #3 ALWAYS!
        scored.Sort((a, b) =>
        {
            int cmp = Math.Round(b.Mech * 100.0, 1).CompareTo(Math.Round(a.Mech * 100.0, 1));
            return cmp != 0 ? cmp : b.Score.CompareTo(a.Score);
        });
        var viableList = scored.Where(item => item.Viable).ToList();
        var selected = viableList.Count > 0 ? viableList.Take(3).ToList() : scored.Take(1).ToList();

        double top1Abs = Math.Round(selected[0].Mech * 100.0, 1);
        double top2Abs = selected.Count > 1 ? Math.Round(selected[1].Mech * 100.0, 1) : 0.0;
        bool severeStress = effEc >= 12.0 || selected[0].Mech < 0.65;

        var topCrops = new List<AiCropCandidate>(selected.Count);
        for (int idx = 0; idx < selected.Count; idx++)
        {
            var item = selected[idx];
            var p = item.Spec;
            double absPct = Math.Round(item.Mech * 100.0, 1);
            if (severeStress) absPct = Math.Min(absPct, 66.0);
            string suitabilityTier = absPct >= 70.0
                ? "Suitable"
                : absPct >= 40.0
                    ? "Marginal"
                    : "Unsuitable — Reclamation Required";
            string tieBand;
            if (idx == 0)
            {
                tieBand = (selected.Count > 1 && Math.Abs(top1Abs - top2Abs) <= 5.0) ? "Statistical Tie (±5 pts)"
                    : (selected.Count > 1 && Math.Abs(top1Abs - top2Abs) <= 10.0) ? "Narrow Lead"
                    : "Clear Lead";
            }
            else
            {
                double gap = top1Abs - absPct;
                tieBand = gap <= 5.0 ? "Statistical Tie (±5 pts)" : (gap <= 10.0 ? "Close Contender" : "Secondary Option");
            }
            string minName = "maas_hoffman_salinity_yield";
            double minVal = item.SSal;
            if (item.SSod < minVal) { minVal = item.SSod; minName = "sodicity_esp_fit"; }
            if (item.SBoron < minVal) { minVal = item.SBoron; minName = "boron_tolerance"; }
            if (item.SPh < minVal) { minVal = item.SPh; minName = "ph_niche_match"; }
            if (item.STemp < minVal) { minVal = item.STemp; minName = "temperature_niche_match"; }
            if (item.SRain < minVal) { minVal = item.SRain; minName = "rainfall_niche_match"; }
            if (item.STex < minVal) { minVal = item.STex; minName = "texture_drainage_fit"; }
            if (item.SDepth < minVal) { minVal = item.SDepth; minName = "rooting_depth_fit"; }
            if (item.SNpk < minVal) { minVal = item.SNpk; minName = "nutrient_supply_fit"; }
            string limFactor = minVal >= 0.85 ? "None (Within Optimal Envelope)" : $"{minName} ({minVal * 100:F0}%)";

            topCrops.Add(new AiCropCandidate
            {
                Crop = p.Crop,
                Confidence = Math.Round(absPct / 100.0, 4),
                AbsoluteSuitabilityPct = absPct,
                SuitabilityTier = suitabilityTier,
                TieBand = tieBand,
                Rank = idx + 1,
                IsProvisional = isProvisional,
                PrimaryLimitingFactor = limFactor,
                EvidenceLevel = (item.Viable && !isProvisional) ? "Mechanistic-Verified (FAO EcoCrop + USDA)" : "Provisional-Stress-Constrained",
                ThresholdSource = "FAO EcoCrop / Maas-Hoffman (1977) / USDA Handbook 60",
                SuitabilityFactors = new Dictionary<string, double>(16)
                {
                    ["maas_hoffman_salinity_yield"] = Math.Round(item.SSal, 3),
                    ["salinity_ec_threshold_dsm"] = p.EcT,
                    ["salinity_slope_pct_per_dsm"] = p.EcSlope,
                    ["sodicity_esp_fit"] = Math.Round(item.SSod, 3),
                    ["sodicity_tolerance"] = Math.Round(item.SSod, 3),
                    ["boron_tolerance"] = Math.Round(item.SBoron, 3),
                    ["water_rsc_factor"] = Math.Round(item.SRsc, 3),
                    ["ph_niche_match"] = Math.Round(item.SPh, 3),
                    ["ph_opt_min"] = p.PhOptMin,
                    ["ph_opt_max"] = p.PhOptMax,
                    ["temperature_niche_match"] = Math.Round(item.STemp, 3),
                    ["rainfall_niche_match"] = Math.Round(item.SRain, 3),
                    ["humidity_pct_observed"] = Math.Round(effHum, 1),
                    ["climate_combined_score"] = Math.Round(Math.Sqrt(Math.Max(0.0, item.STemp * item.SRain)), 3),
                    ["texture_drainage_fit"] = Math.Round(item.STex, 3),
                    ["rooting_depth_fit"] = Math.Round(item.SDepth, 3),
                    ["nutrient_supply_fit"] = Math.Round(item.SNpk, 3)
                }
            });
        }

        int regionalEligibleCount = eligible.Length - humidRemovedCount;
        string eligibilityStatus = viableList.Count >= 3 ? "SUFFICIENT_ELIGIBLE_CROPS" : "INSUFFICIENT_ELIGIBLE_CROPS";
        var regLowCal = (s.Region ?? "").Trim().ToLowerInvariant();
        string calendarContext =
            (regLowCal.Contains("australia") || regLowCal.Contains("brazil") || regLowCal.Contains("south africa") || regLowCal.Contains("argentina") || regLowCal.Contains("chile"))
                ? $"Southern Hemisphere / Non-South-Asian Calendar ({reqSeason} mapped biophysically via local T={s.Temperature:F1}°C & rain={s.Rainfall:F0} mm)"
                : (regLowCal.Contains("germany") || regLowCal.Contains("france") || regLowCal.Contains("ukraine") || regLowCal.Contains("sweden") || regLowCal.Contains("spain") || regLowCal.Contains("turkey") || regLowCal.Contains("canada") || regLowCal.Contains("usa") || regLowCal.Contains("united states") || regLowCal.Contains("california") || regLowCal.Contains("iowa") || regLowCal.Contains("manitoba") || regLowCal.Contains("saskatchewan"))
                    ? $"Northern Temperate Calendar ({reqSeason} mapped biophysically via local T={s.Temperature:F1}°C; spring cereals unlock at T<=19.5°C)"
                    : reqSeason.Equals("Perennial", StringComparison.OrdinalIgnoreCase)
                        ? "Year-Round Perennial / Tropical Plantation Calendar"
                        : $"South Asian / Subtropical {reqSeason} Cropping Calendar";

        var summary = new
        {
            crop_kb_version = CropKbVersion,
            season_evaluated = reqSeason,
            planting_calendar_context = calendarContext,
            eligibility_status = eligibilityStatus,
            eligible_candidates_count = regionalEligibleCount,
            viable_candidates_count = viableList.Count,
            excluded_crops = excluded,
            explanation_note = excluded.Count > 0
                ? $"Returned {topCrops.Count} viable {reqSeason} crop(s) out of {regionalEligibleCount} regional candidates ({eligibilityStatus}); {excluded.Count} candidate(s) explicitly excluded due to hard biological/chemical limits."
                : $"All {regionalEligibleCount} regional {reqSeason} candidates passed Stage 1 hard eligibility constraints."
        };
        return (topCrops, summary);
    }
}
