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
        new("barley",      ["Rabi"],            8.0,  5.0, 5.0, 6.2, 8.3, 9.2,  4, 12, 28.5, 36,  25,  60, 180, 450,  85, 40,  35, 35),
        new("wheat",       ["Rabi"],            6.0,  7.1, 5.0, 6.0, 8.0, 9.0,  4, 14, 27, 35,  30,  70, 200, 500, 110, 50,  40, 25),
        new("mustard",     ["Rabi"],            4.5,  9.5, 5.2, 6.0, 8.2, 9.0,  5, 14, 27, 35,  20,  50, 160, 420,  80, 40,  35, 22),
        new("chickpea",    ["Rabi"],            1.8, 14.0, 5.2, 6.0, 7.8, 8.8,  6, 15, 27, 35,  25,  60, 150, 380,  30, 50,  35, 12),
        new("lentil",      ["Rabi"],            1.7, 15.0, 5.2, 6.0, 7.8, 8.7,  5, 14, 26, 34,  20,  45, 140, 360,  25, 45,  30, 12),
        new("cotton",      ["Kharif"],          7.7,  5.2, 5.2, 6.0, 8.3, 9.2, 15, 22, 36, 45,  30,  65, 160, 360, 110, 50,  45, 30),
        new("rice",        ["Kharif"],          3.0, 12.0, 4.5, 5.5, 7.5, 8.6, 14, 21, 34, 42,  90, 175, 320, 800, 110, 50,  50, 28),
        new("maize",       ["Kharif"],          1.7, 12.0, 5.0, 5.8, 7.6, 8.6, 12, 20, 32, 40,  40,  75, 165, 400, 120, 55,  45, 15),
        new("sugarcane",   ["Kharif"],          1.7,  5.9, 5.0, 5.8, 7.8, 8.8, 15, 24, 36, 44,  65, 120, 260, 600, 150, 70,  80, 20),
        new("jute",        ["Kharif"],          2.2, 11.0, 4.8, 5.6, 7.3, 8.2, 16, 24, 35, 42, 110, 165, 280, 600,  80, 40,  40, 15),
        new("pigeonpeas",  ["Kharif"],          2.0, 11.5, 4.8, 5.5, 7.6, 8.6, 14, 22, 35, 43,  35,  80, 180, 420,  25, 50,  30, 15),
        new("blackgram",   ["Kharif", "Zaid"],  1.8, 13.0, 5.2, 6.0, 7.6, 8.5, 15, 24, 35, 42,  30,  60, 140, 350,  25, 45,  30, 12),
        new("mungbean",    ["Kharif", "Zaid"],  1.8, 14.0, 5.4, 6.2, 7.6, 8.5, 16, 25, 36, 43,  25,  45, 120, 300,  25, 45,  30, 12),
        new("kidneybeans", ["Kharif"],          1.0, 19.0, 5.0, 5.6, 7.0, 8.0, 10, 17, 27, 35,  45,  80, 170, 380,  35, 55,  35, 10),
        new("mothbeans",   ["Zaid"],            3.5,  9.0, 5.2, 6.0, 8.2, 9.0, 18, 26, 38, 46,  15,  35,  95, 250,  20, 35,  25, 20),
        new("watermelon",  ["Zaid"],            2.2, 11.0, 5.2, 6.0, 7.5, 8.3, 16, 24, 34, 42,  20,  40,  95, 240,  95, 45,  65, 15),
        new("muskmelon",   ["Zaid"],            2.2, 10.5, 5.4, 6.0, 7.6, 8.4, 16, 24, 35, 43,  15,  30,  85, 220,  90, 45,  60, 15),
        new("pomegranate", ["Perennial"],       4.5,  8.0, 5.2, 6.0, 8.2, 9.0,  8, 18, 34, 44,  25,  70, 150, 350,  60, 35,  60, 22),
        new("banana",      ["Perennial"],       1.5, 14.0, 5.0, 5.8, 7.2, 8.2, 15, 24, 33, 40,  70, 100, 220, 500, 140, 65, 120, 12),
        new("mango",       ["Perennial"],       2.0, 12.0, 5.0, 5.6, 7.6, 8.5, 12, 24, 36, 45,  40,  85, 160, 380,  80, 40,  75, 15),
        new("grapes",      ["Perennial"],       2.5,  9.6, 5.2, 6.0, 7.6, 8.5,  6, 16, 30, 40,  30,  60, 130, 320,  70, 60, 100, 18),
        new("apple",       ["Perennial"],       1.7, 13.0, 5.0, 5.8, 7.0, 7.8,  2, 12, 24, 32,  50,  95, 160, 360,  75, 50,  90, 10),
        new("orange",      ["Perennial"],       1.7, 16.0, 5.2, 6.0, 7.5, 8.3,  8, 16, 30, 40,  50,  90, 160, 350,  85, 45,  75, 12),
        new("papaya",      ["Perennial"],       2.0, 12.0, 5.2, 6.0, 7.2, 8.0, 15, 24, 35, 42,  60, 110, 220, 480, 110, 55,  95, 12),
        new("coconut",     ["Perennial"],       4.0,  7.5, 5.0, 5.6, 7.8, 8.6, 18, 25, 34, 41,  90, 140, 260, 600,  80, 40,  95, 22),
        new("coffee",      ["Perennial"],       1.2, 18.0, 4.5, 5.2, 6.5, 7.4, 12, 18, 26, 33,  90, 140, 240, 500, 100, 40,  80, 10),
    ];

    private static double Trapezoid(double x, double absMin, double optMin, double optMax, double absMax)
    {
        if (x >= optMin && x <= optMax) return 1.0;
        if (x < optMin)
        {
            if (x <= absMin) return 0.04;
            return 0.04 + 0.96 * ((x - absMin) / Math.Max(1e-6, optMin - absMin));
        }
        if (x >= absMax) return 0.04;
        return 0.04 + 0.96 * ((absMax - x) / Math.Max(1e-6, absMax - optMax));
    }

    public static (double OverallSqi, object Breakdown) ComputeSoilQualityIndex(AnalyzeSoilRequest s)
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

        double gMean =
            Math.Pow(Math.Max(1.0, phScore), 0.24)
            * Math.Pow(Math.Max(1.0, salScore), 0.26)
            * Math.Pow(Math.Max(1.0, sodScore), 0.16)
            * Math.Pow(Math.Max(1.0, ocScore), 0.14)
            * Math.Pow(Math.Max(1.0, nutScore), 0.20);
        var pairs = new (string Name, double Val)[]
        {
            ("Soil Reaction (pH)", phScore),
            ("Salinity (EC)", salScore),
            ("Sodicity (SAR/ESP)", sodScore),
            ("Organic Carbon", ocScore),
            ("NPK Sufficiency", nutScore)
        };
        var limiting = pairs.OrderBy(p => p.Val).First();
        double overall = Math.Round(Math.Clamp(0.55 * gMean + 0.45 * limiting.Val, 1.0, 99.5), 1);

        var breakdown = new
        {
            method = "USDA-NRCS Nonlinear Soil Quality Index (Andrews et al., 2004)",
            overall_sqi = overall,
            limiting_factor = limiting.Name,
            limiting_factor_score = Math.Round(limiting.Val, 1),
            components = new
            {
                ph_score = Math.Round(phScore, 1),
                salinity_score = Math.Round(salScore, 1),
                sodicity_score = Math.Round(sodScore, 1),
                sodicity_basis = sodBasis,
                organic_carbon_score = Math.Round(ocScore, 1),
                nutrient_score = Math.Round(nutScore, 1),
                n_adequacy = Math.Round(nS, 1),
                p_adequacy = Math.Round(pS, 1),
                k_adequacy = Math.Round(kS, 1)
            }
        };
        return (overall, breakdown);
    }

    public static List<AiCropCandidate> EvaluateEcoCropTop3(AnalyzeSoilRequest s, bool isProvisional)
    {
        var reqSeason = string.IsNullOrWhiteSpace(s.Season) ? "Kharif" : s.Season.Trim();
        var eligible = Registry.Where(c => c.Seasons.Any(ss => ss.Equals(reqSeason, StringComparison.OrdinalIgnoreCase))).ToArray();
        if (eligible.Length == 0) eligible = Registry;

        // Agro-Ecological Zone Regional Filter: exclude non-native humid-tropical crops (jute, coffee, coconut) outside humid-tropical zones
        var regLow = (s.Region ?? "").Trim().ToLowerInvariant();
        string[] humidTokens = ["bengal", "bangladesh", "assam", "kerala", "kenya", "brazil", "colombia", "vietnam", "indonesia", "sri lanka", "tropical"];
        if (!humidTokens.Any(tok => regLow.Contains(tok, StringComparison.Ordinal)))
        {
            var filtered = eligible.Where(c => c.Crop is not ("jute" or "coffee" or "coconut")).ToArray();
            if (filtered.Length >= 3) eligible = filtered;
        }

        double? effEsp = s.EspPct;
        if (!effEsp.HasValue && s.Sar.HasValue)
        {
            double g = -0.0126 + 0.01475 * s.Sar.Value;
            effEsp = g > -0.95 ? Math.Clamp(100.0 * g / (1.0 + g), 0.0, 100.0) : 0.0;
        }

        var scored = new List<(string Crop, double Score)>(eligible.Length);
        foreach (var p in eligible)
        {
            double sSal = s.Ec <= p.EcT
                ? 1.0
                : Math.Max(0.02, 1.0 - (p.EcSlope / 100.0) * (s.Ec - p.EcT));
            double salBuffer = s.Ec >= 4.0
                ? 1.0 + 0.08 * Math.Min(1.0, Math.Max(0.0, (p.EcT - 4.0) / 4.0))
                : 1.0;

            double sPh = Trapezoid(s.Ph, p.PhAbsMin, p.PhOptMin, p.PhOptMax, p.PhAbsMax);
            double sTemp = Trapezoid(s.Temperature, p.TempAbsMin, p.TempOptMin, p.TempOptMax, p.TempAbsMax);
            double sRain = Trapezoid(s.Rainfall, p.RainAbsMin, p.RainOptMin, p.RainOptMax, p.RainAbsMax);

            double nFit = Trapezoid(s.Nitrogen, 0.0, p.NDem * 0.65, p.NDem * 1.45, Math.Max(p.NDem * 2.6, 85.0));
            double pFit = Math.Min(1.0, (s.Phosphorus + 10.0) / (p.PDem + 10.0));
            double kFit = Math.Min(1.0, (s.Potassium + 10.0) / (p.KDem + 10.0));
            double sNpk = 0.50 * nFit + 0.28 * pFit + 0.22 * kFit;

            double sSod = (effEsp.HasValue && effEsp.Value > p.EspMax)
                ? Math.Max(0.05, Math.Exp(-0.08 * (effEsp.Value - p.EspMax)))
                : 1.0;

            double sMech =
                Math.Pow(sSal, 0.34)
                * Math.Pow(sPh, 0.20)
                * Math.Pow(sTemp, 0.16)
                * Math.Pow(sRain, 0.15)
                * Math.Pow(sNpk, 0.10)
                * Math.Pow(sSod, 0.05);

            scored.Add((p.Crop, sMech * salBuffer));
        }

        var top3 = scored.OrderByDescending(x => x.Score).Take(3).ToList();
        double total = top3.Sum(x => x.Score);
        if (total <= 1e-9) total = 1.0;

        return top3.Select((item, idx) => new AiCropCandidate
        {
            Crop = item.Crop,
            Confidence = Math.Round(item.Score / total, 4),
            Rank = idx + 1,
            IsProvisional = isProvisional
        }).ToList();
    }
}
