using System.Text.Json;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using TerraMind.Server.Application.DTOs;
using TerraMind.Server.Domain.Entities;

namespace TerraMind.Server.Infrastructure.Reporting;

public interface ISoilReportPdfService
{
    byte[] GenerateSoilReportPdf(SoilSample sample, AdvisoryReport? latestAdvisory);
}

public sealed class SoilReportPdfService : ISoilReportPdfService
{
    private const string BrandMarkSvg = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64" width="38" height="38">
          <circle cx="32" cy="32" r="30" fill="#047857"/>
          <path d="M18 42C18 26 30 16 47 16C47 33 37 46 21 46C20 46 18 44 18 42Z" fill="#A7F3D0" opacity="0.28"/>
          <path d="M22 44C26 34 34 26 45 20" stroke="#FAFAFA" stroke-width="3.2" stroke-linecap="round" fill="none"/>
          <path d="M26 36C29 31 35 28 41 28" stroke="#34D399" stroke-width="2.4" stroke-linecap="round" fill="none"/>
          <circle cx="45" cy="20" r="3" fill="#34D399"/>
        </svg>
        """;

    static SoilReportPdfService()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] GenerateSoilReportPdf(SoilSample sample, AdvisoryReport? latestAdvisory)
    {
        var topCrops = JsonSerializer.Deserialize<List<AiCropCandidate>>(sample.TopCropsJson) ?? [];
        var shapItems = JsonSerializer.Deserialize<List<AiShapAttribution>>(sample.ShapFertilityJson) ?? [];
        var envTelemetry = string.IsNullOrWhiteSpace(sample.EnvironmentalTelemetryJson)
            ? null
            : JsonSerializer.Deserialize<EnvironmentalTelemetryDto>(sample.EnvironmentalTelemetryJson, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        // TerraMind Futuristic Emerald + Obsidian Design System Tokens (matching Web UI)
        const string obsidian = "#0B0B0F";
        const string surfaceDark = "#121218";
        const string emerald = "#047857";
        const string emeraldDark = "#065F46";
        const string mint = "#34D399";
        const string mintSoft = "#ECFDF5";
        const string slate = "#475569";
        const string ink = "#0F172A";
        const string lightBg = "#F6F8FA";
        const string borderHairline = "#D5E0DB";
        const string danger = "#DC2626";
        const string dangerSoft = "#FEF2F2";

        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(34);
                page.DefaultTextStyle(x => x.FontSize(9.8f).FontColor(ink));

                page.Header().BorderBottom(1.2f).BorderColor(emerald).PaddingBottom(10).Row(row =>
                {
                    row.ConstantItem(40).AlignMiddle().Svg(BrandMarkSvg);
                    row.RelativeItem().PaddingLeft(10).AlignMiddle().Column(col =>
                    {
                        col.Item().Text("TERRAMIND").FontSize(20).Bold().FontColor(obsidian).LetterSpacing(0.10f);
                        col.Item().Text("GLOBAL SOIL INTELLIGENCE & PRECISION CROP REPORT")
                            .FontSize(8.0f).SemiBold().FontColor(emerald).LetterSpacing(0.06f);
                    });
                    row.ConstantItem(185).AlignRight().AlignMiddle().Column(col =>
                    {
                        col.Item().Text($"Sample Code: {sample.SampleCode}").Bold().FontSize(9.2f).FontColor(obsidian);
                        col.Item().Text($"Issued: {sample.CreatedAtUtc:yyyy-MM-dd HH:mm} UTC").FontSize(8.2f).FontColor(slate);
                        if (!string.IsNullOrWhiteSpace(sample.Region))
                            col.Item().Text($"Region: {sample.Region}").FontSize(8.2f).FontColor(emeraldDark).SemiBold();
                    });
                });

                page.Content().PaddingVertical(14).Column(col =>
                {
                    col.Spacing(13);

                    // Obsidian + Emerald Hero KPI Summary Banner
                    col.Item().Background(obsidian).Border(1).BorderColor(emerald).Padding(14).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("SOIL FERTILITY DIAGNOSIS").FontSize(7.5f).FontColor("#A1A1AA").LetterSpacing(0.08f);
                            c.Item().PaddingTop(2).Text(sample.FertilityClass.ToUpperInvariant()).FontSize(12.5f).Bold().FontColor(Colors.White);
                        });
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("SOIL HEALTH INDEX").FontSize(7.5f).FontColor("#A1A1AA").LetterSpacing(0.08f);
                            c.Item().PaddingTop(2).Text($"{sample.SoilHealthScore:F1} / 100").FontSize(13.5f).Bold().FontColor(mint);
                        });
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("PRIMARY CROP MATCH").FontSize(7.5f).FontColor("#A1A1AA").LetterSpacing(0.08f);
                            c.Item().PaddingTop(2).Text($"{sample.TopRecommendedCrop.ToUpperInvariant()} ({sample.TopCropConfidence * 100:F1}%)")
                                .FontSize(12.5f).Bold().FontColor(Colors.White);
                        });
                    });

                    // Section 1: Laboratory Physicochemical Measurements
                    col.Item().BorderLeft(3).BorderColor(emerald).PaddingLeft(8)
                        .Text("1. Laboratory Physicochemical Measurements").FontSize(11.5f).Bold().FontColor(obsidian);

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn();
                            cols.RelativeColumn();
                            cols.RelativeColumn();
                            cols.RelativeColumn();
                        });

                        void AddCell(string label, string value)
                        {
                            table.Cell().Border(0.5f).BorderColor(borderHairline).Background(lightBg).Padding(7).Column(c =>
                            {
                                c.Item().Text(label).FontSize(7.8f).FontColor(slate);
                                c.Item().PaddingTop(1).Text(value).FontSize(10.0f).Bold().FontColor(obsidian);
                            });
                        }

                        AddCell("Nitrogen (N)", $"{sample.Nitrogen:F1} kg/ha");
                        AddCell("Phosphorus (P)", $"{sample.Phosphorus:F1} kg/ha");
                        AddCell("Potassium (K)", $"{sample.Potassium:F1} kg/ha");
                        AddCell("Soil Reaction (pH)", $"{sample.Ph:F2}");
                        AddCell("Salinity (ECe)", $"{sample.Ec:F2} dS/m");
                        AddCell("Organic Carbon", $"{sample.OrganicCarbon:F2} %");
                        AddCell("Temperature", $"{sample.Temperature:F1} °C");
                        AddCell("Rainfall", $"{sample.Rainfall:F1} mm");
                        AddCell("Humidity", $"{sample.Humidity:F1} %");
                        AddCell("Soil Texture", sample.SoilTexture);
                        AddCell("Cropping Season", sample.Season);
                        AddCell("Plot Reference (Decrypted)", sample.EncryptedPlotIdentifier ?? "N/A");
                        AddCell("SAR / ESP (%)", sample.Sar.HasValue || sample.EspPct.HasValue
                            ? $"SAR: {sample.Sar?.ToString("F2") ?? "N/M"} | ESP: {sample.EspPct?.ToString("F1") ?? "N/M"}%"
                            : "UNVERIFIED (Not Measured)");
                        AddCell("CEC / CaCO₃", $"{(sample.CecCmolKg.HasValue ? $"{sample.CecCmolKg:F1} cmol+/kg" : "N/M")} | {(sample.CaCo3Pct.HasValue ? $"{sample.CaCo3Pct:F1}%" : "N/M")}");
                        AddCell("Micronutrients (Zn/Fe/B)", $"Zn:{sample.ZincMgKg?.ToString("F2") ?? "N/M"} Fe:{sample.IronMgKg?.ToString("F1") ?? "N/M"} B:{sample.BoronMgKg?.ToString("F2") ?? "N/M"}");
                        AddCell("LIMS QC / Provenance", $"{sample.QcStatus} ({sample.DataProvenance})");
                    });

                    if (sample.AgronomistReviewRequired || sample.RecommendationStatus == "PROVISIONAL_REQUIRES_EXPERT_VERIFICATION")
                    {
                        col.Item().Border(1.2f).BorderColor(danger).Background(dangerSoft).Padding(9).Column(warn =>
                        {
                            warn.Item().Text("PROVISIONAL REPORT — AGRONOMIST HUMAN-IN-THE-LOOP SIGN-OFF REQUIRED")
                                .FontSize(9.2f).Bold().FontColor(danger);
                            warn.Item().PaddingTop(2).Text($"Status: {sample.RecommendationStatus} | Rule Engine: {sample.RuleEngineVersion} | Model: {sample.ModelVersionUsed}. " +
                                "Do not apply gypsum, lime, or bulk fertilizers before laboratory verification (SAR/ESP/SMP buffer) and certified agronomist review.")
                                .FontSize(8.2f).FontColor(ink);
                        });
                    }

                    if (envTelemetry is not null)
                    {
                        col.Item().BorderLeft(3).BorderColor(emerald).PaddingLeft(8)
                            .Text("1B. NASA POWER & Open-Meteo Satellite Environmental Factors").FontSize(11.5f).Bold().FontColor(obsidian);

                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn();
                                cols.RelativeColumn();
                                cols.RelativeColumn();
                                cols.RelativeColumn();
                            });

                            void AddEnvCell(string label, string value)
                            {
                                table.Cell().Border(0.5f).BorderColor(borderHairline).Background(mintSoft).Padding(7).Column(c =>
                                {
                                    c.Item().Text(label).FontSize(7.8f).FontColor(emeraldDark);
                                    c.Item().PaddingTop(1).Text(value).FontSize(9.8f).Bold().FontColor(obsidian);
                                });
                            }

                            AddEnvCell("GPS Coordinates", envTelemetry.Latitude.HasValue && envTelemetry.Longitude.HasValue
                                ? $"{envTelemetry.Latitude:F4}, {envTelemetry.Longitude:F4}" : "N/A");
                            AddEnvCell("Root-Zone Moisture", envTelemetry.SoilMoistureM3M3.HasValue
                                ? $"{envTelemetry.SoilMoistureM3M3:F3} m³/m³" : "N/A");
                            AddEnvCell("NASA Solar Radiation", envTelemetry.SolarRadiationMjM2Day.HasValue
                                ? $"{envTelemetry.SolarRadiationMjM2Day:F2} MJ/m²/d" : "N/A");
                            AddEnvCell("FAO ET₀ Evap", envTelemetry.EvapotranspirationEt0MmDay.HasValue
                                ? $"{envTelemetry.EvapotranspirationEt0MmDay:F2} mm/day" : "N/A");
                            AddEnvCell("Soil Temp (0-6 cm)", envTelemetry.SoilTemperatureC.HasValue
                                ? $"{envTelemetry.SoilTemperatureC:F1} °C" : "N/A");
                            AddEnvCell("Wind Speed (2m)", envTelemetry.WindSpeedMs.HasValue
                                ? $"{envTelemetry.WindSpeedMs:F2} m/s" : "N/A");
                            AddEnvCell("Vapor Pressure Deficit", envTelemetry.VaporPressureDeficitKpa.HasValue
                                ? $"{envTelemetry.VaporPressureDeficitKpa:F2} kPa" : "N/A");
                            AddEnvCell("Dew Point / NDVI Proxy", $"{envTelemetry.DewPointC?.ToString("F1") ?? "-"} °C / {envTelemetry.EstimatedVegetationVigorIndex?.ToString("F2") ?? "-"}");
                        });

                        if (!string.IsNullOrWhiteSpace(envTelemetry.MoistureStatus))
                        {
                            col.Item().Background(mintSoft).BorderLeft(2.5f).BorderColor(emerald).Padding(7)
                                .Text($"Satellite Moisture Diagnosis: {envTelemetry.MoistureStatus}")
                                .FontSize(8.8f).SemiBold().FontColor(emeraldDark);
                        }
                    }

                    // Section 1C: FAO-29 Irrigation Water Quality & 3-Season Salinity Accumulation (when measured)
                    if (!string.IsNullOrWhiteSpace(sample.SoilConstraintsJson))
                    {
                        try
                        {
                            using var scDoc = JsonDocument.Parse(sample.SoilConstraintsJson);
                            if (scDoc.RootElement.TryGetProperty("irrigation_water_quality", out var wqEl)
                                && wqEl.ValueKind == JsonValueKind.Object)
                            {
                                bool hasWaterData =
                                    (wqEl.TryGetProperty("water_ec_ds_m", out var ecwEl) && ecwEl.ValueKind == JsonValueKind.Number)
                                    || (wqEl.TryGetProperty("water_sar", out var sarwEl) && sarwEl.ValueKind == JsonValueKind.Number)
                                    || (wqEl.TryGetProperty("water_rsc_meq_l", out var rscEl) && rscEl.ValueKind == JsonValueKind.Number);
                                if (hasWaterData)
                                {
                                    var wqStatus = wqEl.TryGetProperty("status", out var st) ? st.GetString() : "Measured";
                                    var accumRisk = wqEl.TryGetProperty("three_season_accumulation_risk", out var ar) ? ar.GetString() : "Low";
                                    var lrMod = wqEl.TryGetProperty("leaching_requirement_moderate_crop_pct", out var lm) && lm.ValueKind == JsonValueKind.Number ? $"{lm.GetDouble():F1}%" : "N/A";
                                    var lrTol = wqEl.TryGetProperty("leaching_requirement_tolerant_crop_pct", out var lt) && lt.ValueKind == JsonValueKind.Number ? $"{lt.GetDouble():F1}%" : "N/A";
                                    var s1Ec = wqEl.TryGetProperty("projected_ece_season_1_ds_m", out var s1) && s1.ValueKind == JsonValueKind.Number ? $"{s1.GetDouble():F2}" : "-";
                                    var s3Ec = wqEl.TryGetProperty("projected_ece_season_3_ds_m", out var s3) && s3.ValueKind == JsonValueKind.Number ? $"{s3.GetDouble():F2}" : "-";
                                    var gypW = wqEl.TryGetProperty("water_gypsum_kg_per_1000m3", out var gw) && gw.ValueKind == JsonValueKind.Number ? $" | Water Gypsum (RSC): {gw.GetDouble():F1} kg/1000m³" : "";

                                    col.Item().BorderLeft(3).BorderColor(emerald).PaddingLeft(8)
                                        .Text("1C. FAO-29 Irrigation Water Intelligence & 3-Season Root-Zone Salinity Drift").FontSize(11).Bold().FontColor(obsidian);
                                    col.Item().Background(lightBg).Border(0.5f).BorderColor(borderHairline).Padding(8)
                                        .Text($"Water Quality: {wqStatus} | 3-Season Accumulation Risk: {accumRisk} | FAO-29 Leaching Req (Mod/Tol Crop): {lrMod} / {lrTol} | Projected Root-Zone ECe (Season 1 → Season 3): {s1Ec} → {s3Ec} dS/m{gypW}")
                                        .FontSize(8.5f).FontColor(ink);
                                }
                            }
                        }
                        catch { /* optional telemetry block */ }
                    }

                    // Section 2: Top Crop Suitability Rankings (Absolute Suitability + Tie Band)
                    col.Item().BorderLeft(3).BorderColor(emerald).PaddingLeft(8)
                        .Text("2. Biophysical Crop Suitability Rankings (Absolute Suitability & Tie Band)").FontSize(11.5f).Bold().FontColor(obsidian);

                    if (!string.IsNullOrWhiteSpace(sample.SoilConstraintsJson))
                    {
                        try
                        {
                            using var csDoc = JsonDocument.Parse(sample.SoilConstraintsJson);
                            if (csDoc.RootElement.TryGetProperty("crop_evaluation_summary", out var cesEl) && cesEl.ValueKind == JsonValueKind.Object)
                            {
                                var calCtx = cesEl.TryGetProperty("planting_calendar_context", out var cc) ? cc.GetString() : null;
                                var eligStat = cesEl.TryGetProperty("eligibility_status", out var es) ? es.GetString() : null;
                                var viableCnt = cesEl.TryGetProperty("viable_candidates_count", out var vc) && vc.ValueKind == JsonValueKind.Number ? vc.GetInt32() : topCrops.Count;
                                if (!string.IsNullOrWhiteSpace(calCtx))
                                    col.Item().Text($"Planting Calendar Context: {calCtx}").FontSize(8.2f).FontColor(slate);
                                if (string.Equals(eligStat, "INSUFFICIENT_ELIGIBLE_CROPS", StringComparison.OrdinalIgnoreCase))
                                {
                                    col.Item().Border(0.8f).BorderColor("#D97706").Background("#FFFBEB").Padding(6)
                                        .Text($"INSUFFICIENT ELIGIBLE CROPS ({viableCnt}/3 viable): Severe soil or climate constraints eliminated most candidates. Prioritize remediation before routine cropping.")
                                        .FontSize(8.2f).SemiBold().FontColor("#92400E");
                                }
                            }
                        }
                        catch { /* optional summary metadata */ }
                    }

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(40);
                            cols.RelativeColumn(1.7f);
                            cols.RelativeColumn(1.0f);
                            cols.RelativeColumn(1.3f);
                            cols.RelativeColumn(1.3f);
                        });
                        table.Header(h =>
                        {
                            h.Cell().Background(obsidian).Padding(6).Text("Rank").FontColor(Colors.White).Bold().FontSize(9);
                            h.Cell().Background(obsidian).Padding(6).Text("Candidate Crop").FontColor(Colors.White).Bold().FontSize(9);
                            h.Cell().Background(obsidian).Padding(6).Text("Suitability").FontColor(mint).Bold().FontSize(9);
                            h.Cell().Background(obsidian).Padding(6).Text("Viability Tier").FontColor(Colors.White).Bold().FontSize(9);
                            h.Cell().Background(obsidian).Padding(6).Text("Tie Band").FontColor(Colors.White).Bold().FontSize(9);
                        });
                        foreach (var crop in topCrops)
                        {
                            var absSuit = crop.AbsoluteSuitabilityPct ?? Math.Round(crop.Confidence * 100.0, 1);
                            var tier = !string.IsNullOrWhiteSpace(crop.SuitabilityTier)
                                ? crop.SuitabilityTier
                                : (absSuit >= 70.0 ? "Suitable" : absSuit >= 40.0 ? "Marginal" : "Unsuitable");
                            var tierColor = absSuit >= 70.0 ? emerald : (absSuit >= 40.0 ? "#B45309" : danger);
                            var tieBand = string.IsNullOrWhiteSpace(crop.TieBand)
                                ? (crop.Rank == 1 ? "Top Match" : "Alternative")
                                : crop.TieBand;
                            table.Cell().BorderBottom(0.5f).BorderColor(borderHairline).Padding(6).Text($"#{crop.Rank}").Bold().FontColor(obsidian);
                            table.Cell().BorderBottom(0.5f).BorderColor(borderHairline).Padding(6).Text(crop.Crop.Replace("_", " ").ToUpperInvariant()).SemiBold();
                            table.Cell().BorderBottom(0.5f).BorderColor(borderHairline).Padding(6).Text($"{absSuit:F1}%").FontColor(tierColor).Bold();
                            table.Cell().BorderBottom(0.5f).BorderColor(borderHairline).Padding(6).Text(tier).FontColor(tierColor).SemiBold().FontSize(8.4f);
                            table.Cell().BorderBottom(0.5f).BorderColor(borderHairline).Padding(6).Text(tieBand).FontColor(slate).FontSize(8.4f);
                        }
                    });

                    // Section 3: Explainable AI (SHAP) Drivers
                    if (shapItems.Count > 0)
                    {
                        col.Item().BorderLeft(3).BorderColor(emerald).PaddingLeft(8)
                            .Text("3. Explainable AI (SHAP TreeExplainer) Soil Drivers").FontSize(11.5f).Bold().FontColor(obsidian);

                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(2);
                                cols.RelativeColumn(1);
                                cols.RelativeColumn(1);
                                cols.RelativeColumn(1);
                            });

                            table.Header(h =>
                            {
                                h.Cell().Background(surfaceDark).Padding(5).Text("Feature").FontColor(Colors.White).Bold().FontSize(9);
                                h.Cell().Background(surfaceDark).Padding(5).Text("Measured").FontColor(Colors.White).Bold().FontSize(9);
                                h.Cell().Background(surfaceDark).Padding(5).Text("SHAP Impact").FontColor(mint).Bold().FontSize(9);
                                h.Cell().Background(surfaceDark).Padding(5).Text("Direction").FontColor(Colors.White).Bold().FontSize(9);
                            });

                            foreach (var item in shapItems.Take(6))
                            {
                                table.Cell().BorderBottom(0.5f).BorderColor(borderHairline).Padding(5).Text(item.DisplayName);
                                table.Cell().BorderBottom(0.5f).BorderColor(borderHairline).Padding(5).Text($"{item.RawValue:F2}");
                                table.Cell().BorderBottom(0.5f).BorderColor(borderHairline).Padding(5)
                                    .Text($"{item.ShapValue:+0.0000;-0.0000}")
                                    .FontColor(item.ShapValue >= 0 ? emerald : danger).Bold();
                                table.Cell().BorderBottom(0.5f).BorderColor(borderHairline).Padding(5).Text(item.Direction.ToUpperInvariant()).FontSize(8.6f).FontColor(slate);
                            }
                        });
                    }

                    // Section 4: AI Agronomic Advisory
                    if (latestAdvisory is not null && !string.IsNullOrWhiteSpace(latestAdvisory.EncryptedAdvisoryMarkdown))
                    {
                        col.Item().BorderLeft(3).BorderColor(emerald).PaddingLeft(8)
                            .Text($"4. AI Agronomic Advisory ({latestAdvisory.ModelUsed} + MCP)").FontSize(11.5f).Bold().FontColor(obsidian);

                        var cleanText = latestAdvisory.EncryptedAdvisoryMarkdown
                            .Replace("### ", "")
                            .Replace("## ", "")
                            .Replace("**", "")
                            .Replace("`", "");

                        col.Item().Background(lightBg).Border(0.5f).BorderColor(borderHairline).BorderLeft(3).BorderColor(emerald).Padding(10)
                            .Text(cleanText).FontSize(8.8f).LineHeight(1.38f).FontColor(ink);
                    }

                    // Section 5: Field Agronomist Notes
                    if (!string.IsNullOrWhiteSpace(sample.EncryptedFieldNotes))
                    {
                        col.Item().BorderLeft(3).BorderColor(emerald).PaddingLeft(8)
                            .Text("5. Field Agronomist Notes (AES-256-GCM Decrypted)").FontSize(11).Bold().FontColor(obsidian);
                        col.Item().Border(0.5f).BorderColor(borderHairline).Background(lightBg).Padding(8)
                            .Text(sample.EncryptedFieldNotes).FontSize(9);
                    }

                    // Section 6: Tamper-Evident Digital Verification Certificate (Emerald Theme)
                    var checksum = ReportVerificationHelper.ComputeChecksum(sample);
                    var verifySvg = ReportVerificationHelper.BuildVerificationMatrixSvg(checksum);
                    col.Item().Border(1.0f).BorderColor(emerald).Background(mintSoft).Padding(10).Row(row =>
                    {
                        row.ConstantItem(68).AlignMiddle().Svg(verifySvg);
                        row.RelativeItem().PaddingLeft(12).Column(vc =>
                        {
                            vc.Item().Text("DIGITAL RECORD VERIFICATION CERTIFICATE").FontSize(8.8f).Bold().FontColor(emeraldDark);
                            vc.Item().PaddingTop(2).Text($"Sample Code: {sample.SampleCode}   |   QC Status: {sample.QcStatus}   |   Rule Engine: {sample.RuleEngineVersion ?? "TM-AGRO-2.0.0"}")
                                .FontSize(8.4f).SemiBold().FontColor(obsidian);
                            vc.Item().PaddingTop(2).Text($"Report Integrity ID (SHA-256 prefix, 16 hex): TM-VERIFY-{checksum}").FontSize(8.3f).FontColor(emerald).Bold();
                            vc.Item().PaddingTop(2).Text($"Verify record online at: /verify/{sample.SampleCode}   •   Storage: AES-256-GCM encrypted DB + pgvector index")
                                .FontSize(7.5f).FontColor(slate);
                        });
                    });
                });

                page.Footer().BorderTop(0.5f).BorderColor(borderHairline).PaddingTop(6).AlignCenter().Text(text =>
                {
                    text.Span($"TerraMind Group No. 7 • Integrity ID: TM-VERIFY-{ReportVerificationHelper.ComputeChecksum(sample)} (SHA-256 16-hex prefix) • Storage: AES-256-GCM  |  Page ")
                        .FontSize(7.6f).FontColor(slate);
                    text.CurrentPageNumber().FontSize(7.8f).Bold().FontColor(emeraldDark);
                });
            });
        });

        return doc.GeneratePdf();
    }
}
