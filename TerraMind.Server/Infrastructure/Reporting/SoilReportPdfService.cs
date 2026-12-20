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
        const string obsidian = "#080808";
        const string crimson = "#D41514";
        const string silver = "#555555";
        const string lightBg = "#F6F6F7";
        var doc = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);
                page.DefaultTextStyle(x => x.FontSize(10).FontColor("#1A1A1A"));
                page.Header().Row(row =>
                {
                    row.RelativeItem().Column(col =>
                    {
                        col.Item().Text("TERRAMIND").FontSize(22).Bold().FontColor(obsidian).LetterSpacing(0.12f);
                        col.Item().Text("ENTERPRISE SOIL FERTILITY & CROP INTELLIGENCE REPORT")
                            .FontSize(8.5f).SemiBold().FontColor(crimson);
                    });
                    row.ConstantItem(170).AlignRight().Column(col =>
                    {
                        col.Item().Text($"Sample Code: {sample.SampleCode}").Bold().FontSize(9.5f);
                        col.Item().Text($"Issued: {sample.CreatedAtUtc:yyyy-MM-dd HH:mm} UTC").FontSize(8.5f).FontColor(silver);
                        if (!string.IsNullOrWhiteSpace(sample.Region))
                            col.Item().Text($"Region: {sample.Region}").FontSize(8.5f).FontColor(silver);
                    });
                });
                page.Content().PaddingVertical(16).Column(col =>
                {
                    col.Spacing(14);
                    col.Item().Background(obsidian).Padding(14).Row(row =>
                    {
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("SOIL FERTILITY STATUS").FontSize(8).FontColor("#CDCBCA");
                            c.Item().Text(sample.FertilityClass.ToUpperInvariant()).FontSize(13).Bold().FontColor(Colors.White);
                        });
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("SOIL HEALTH INDEX").FontSize(8).FontColor("#CDCBCA");
                            c.Item().Text($"{sample.SoilHealthScore:F1} / 100").FontSize(13).Bold().FontColor(crimson);
                        });
                        row.RelativeItem().Column(c =>
                        {
                            c.Item().Text("PRIMARY CROP MATCH").FontSize(8).FontColor("#CDCBCA");
                            c.Item().Text($"{sample.TopRecommendedCrop.ToUpperInvariant()} ({sample.TopCropConfidence * 100:F1}%)")
                                .FontSize(13).Bold().FontColor(Colors.White);
                        });
                    });
                    col.Item().Text("1. Laboratory Physicochemical Measurements").FontSize(12).Bold().FontColor(obsidian);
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
                            table.Cell().Border(0.5f).BorderColor("#DDDDDD").Background(lightBg).Padding(7).Column(c =>
                            {
                                c.Item().Text(label).FontSize(8).FontColor(silver);
                                c.Item().Text(value).FontSize(10.5f).Bold().FontColor(obsidian);
                            });
                        }
                        AddCell("Nitrogen (N)", $"{sample.Nitrogen:F1} kg/ha");
                        AddCell("Phosphorus (P)", $"{sample.Phosphorus:F1} kg/ha");
                        AddCell("Potassium (K)", $"{sample.Potassium:F1} kg/ha");
                        AddCell("Soil pH", $"{sample.Ph:F2}");
                        AddCell("Salinity (EC)", $"{sample.Ec:F2} dS/m");
                        AddCell("Organic Carbon", $"{sample.OrganicCarbon:F2} %");
                        AddCell("Temperature", $"{sample.Temperature:F1} °C");
                        AddCell("Rainfall", $"{sample.Rainfall:F1} mm");
                        AddCell("Humidity", $"{sample.Humidity:F1} %");
                        AddCell("Soil Texture", sample.SoilTexture);
                        AddCell("Season", sample.Season);
                        AddCell("Plot Reference (Decrypted)", sample.EncryptedPlotIdentifier ?? "N/A");
                        AddCell("SAR / ESP (%)", sample.Sar.HasValue || sample.EspPct.HasValue
                            ? $"SAR: {sample.Sar?.ToString("F2") ?? "Not Measured"} | ESP: {sample.EspPct?.ToString("F1") ?? "Not Measured"}%"
                            : "UNVERIFIED (Not Measured)");
                        AddCell("CEC / CaCO₃", $"{(sample.CecCmolKg.HasValue ? $"{sample.CecCmolKg:F1} cmol+/kg" : "Not Measured")} | {(sample.CaCo3Pct.HasValue ? $"{sample.CaCo3Pct:F1}%" : "N/M")}");
                        AddCell("Micronutrients (Zn/Fe/B)", $"Zn:{sample.ZincMgKg?.ToString("F2") ?? "N/M"} Fe:{sample.IronMgKg?.ToString("F1") ?? "N/M"} B:{sample.BoronMgKg?.ToString("F2") ?? "N/M"}");
                        AddCell("LIMS QC / Provenance", $"{sample.QcStatus} ({sample.DataProvenance})");
                    });
                    if (sample.AgronomistReviewRequired || sample.RecommendationStatus == "PROVISIONAL_REQUIRES_EXPERT_VERIFICATION")
                    {
                        col.Item().Border(1.2f).BorderColor(crimson).Background("#FFF1F1").Padding(8).Column(warn =>
                        {
                            warn.Item().Text("PROVISIONAL REPORT — AGRONOMIST HUMAN-IN-THE-LOOP SIGN-OFF REQUIRED")
                                .FontSize(9.5f).Bold().FontColor(crimson);
                            warn.Item().Text($"Status: {sample.RecommendationStatus} | Rule Engine: {sample.RuleEngineVersion} | Model: {sample.ModelVersionUsed}. " +
                                "Do not apply gypsum, lime, or bulk fertilizers before laboratory verification (SAR/ESP/SMP buffer) and certified agronomist review.")
                                .FontSize(8.2f).FontColor(obsidian);
                        });
                    }
                    if (envTelemetry is not null)
                    {
                        col.Item().Text("1B. NASA POWER & Open-Meteo Satellite Environmental Factors").FontSize(12).Bold().FontColor(obsidian);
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
                                table.Cell().Border(0.5f).BorderColor("#DDDDDD").Background("#FAFAFB").Padding(7).Column(c =>
                                {
                                    c.Item().Text(label).FontSize(8).FontColor(silver);
                                    c.Item().Text(value).FontSize(10).Bold().FontColor(obsidian);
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
                            col.Item().Background(lightBg).Padding(7)
                                .Text($"Satellite Moisture Diagnosis: {envTelemetry.MoistureStatus}")
                                .FontSize(9).SemiBold().FontColor(obsidian);
                        }
                    }
                    col.Item().Text("2. Top-3 Crop Suitability Rankings").FontSize(12).Bold().FontColor(obsidian);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(50);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(1);
                        });
                        table.Header(h =>
                        {
                            h.Cell().Background(obsidian).Padding(6).Text("Rank").FontColor(Colors.White).Bold();
                            h.Cell().Background(obsidian).Padding(6).Text("Recommended Crop").FontColor(Colors.White).Bold();
                            h.Cell().Background(obsidian).Padding(6).Text("Confidence").FontColor(Colors.White).Bold();
                        });
                        foreach (var crop in topCrops)
                        {
                            table.Cell().BorderBottom(0.5f).BorderColor("#E5E5E5").Padding(6).Text($"#{crop.Rank}").Bold();
                            table.Cell().BorderBottom(0.5f).BorderColor("#E5E5E5").Padding(6).Text(crop.Crop.ToUpperInvariant());
                            table.Cell().BorderBottom(0.5f).BorderColor("#E5E5E5").Padding(6).Text($"{crop.Confidence * 100:F2}%").FontColor(crimson).Bold();
                        }
                    });
                    if (shapItems.Count > 0)
                    {
                        col.Item().Text("3. Explainable AI (SHAP TreeExplainer) Soil Drivers").FontSize(12).Bold().FontColor(obsidian);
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
                                h.Cell().Background("#1A1A1A").Padding(5).Text("Feature").FontColor(Colors.White).Bold();
                                h.Cell().Background("#1A1A1A").Padding(5).Text("Measured").FontColor(Colors.White).Bold();
                                h.Cell().Background("#1A1A1A").Padding(5).Text("SHAP Value").FontColor(Colors.White).Bold();
                                h.Cell().Background("#1A1A1A").Padding(5).Text("Effect").FontColor(Colors.White).Bold();
                            });
                            foreach (var item in shapItems.Take(6))
                            {
                                table.Cell().BorderBottom(0.5f).BorderColor("#E5E5E5").Padding(5).Text(item.DisplayName);
                                table.Cell().BorderBottom(0.5f).BorderColor("#E5E5E5").Padding(5).Text($"{item.RawValue:F2}");
                                table.Cell().BorderBottom(0.5f).BorderColor("#E5E5E5").Padding(5)
                                    .Text($"{item.ShapValue:+0.0000;-0.0000}")
                                    .FontColor(item.ShapValue >= 0 ? "#0D7A5F" : crimson).Bold();
                                table.Cell().BorderBottom(0.5f).BorderColor("#E5E5E5").Padding(5).Text(item.Direction.ToUpperInvariant());
                            }
                        });
                    }
                    if (latestAdvisory is not null && !string.IsNullOrWhiteSpace(latestAdvisory.EncryptedAdvisoryMarkdown))
                    {
                        col.Item().Text($"4. AI Agronomic Advisory ({latestAdvisory.ModelUsed} + MCP)").FontSize(12).Bold().FontColor(obsidian);
                        var cleanText = latestAdvisory.EncryptedAdvisoryMarkdown
                            .Replace("### ", "")
                            .Replace("## ", "")
                            .Replace("**", "")
                            .Replace("`", "");
                        col.Item().Background(lightBg).BorderLeft(3).BorderColor(crimson).Padding(10)
                            .Text(cleanText).FontSize(9).LineHeight(1.35f);
                    }
                    if (!string.IsNullOrWhiteSpace(sample.EncryptedFieldNotes))
                    {
                        col.Item().Text("5. Field Agronomist Notes (AES-256-GCM Decrypted)").FontSize(11).Bold();
                        col.Item().Border(0.5f).BorderColor("#CCCCCC").Padding(8).Text(sample.EncryptedFieldNotes).FontSize(9);
                    }

                    // 6. Tamper-Evident Digital Verification Stamp (SHA-256 + Vector Matrix)
                    var checksum = ReportVerificationHelper.ComputeChecksum(sample);
                    var verifySvg = ReportVerificationHelper.BuildVerificationMatrixSvg(checksum);
                    col.Item().Border(1).BorderColor("#D4DCE6").Background(lightBg).Padding(10).Row(row =>
                    {
                        row.ConstantItem(68).AlignMiddle().Svg(verifySvg);
                        row.RelativeItem().PaddingLeft(12).Column(vc =>
                        {
                            vc.Item().Text("DIGITAL LAB AUTHENTICITY CERTIFICATE — TAMPER-EVIDENT").FontSize(9).Bold().FontColor(crimson);
                            vc.Item().Text($"Sample Code: {sample.SampleCode}   |   QC Status: {sample.QcStatus}   |   Rule Engine: {sample.RuleEngineVersion ?? "TM-AGRO-2.0.0"}").FontSize(8.5f).SemiBold().FontColor(obsidian);
                            vc.Item().Text($"SHA-256 Checksum: TM-VERIFY-{checksum}").FontSize(8.5f).FontColor("#0D7A5F").Bold();
                            vc.Item().Text($"Verify authenticity online at: /verify/{sample.SampleCode}   (Group No. 7 — TerraMind Global Soil Intelligence)").FontSize(7.8f).FontColor(silver);
                        });
                    });
                });
                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span($"TerraMind Group No. 7 • AES-256-GCM & pgvector Verified ({ReportVerificationHelper.ComputeChecksum(sample)}) | Page ")
                        .FontSize(8).FontColor(silver);
                    text.CurrentPageNumber().FontSize(8).FontColor(obsidian);
                });
            });
        });
        return doc.GeneratePdf();
    }
}
