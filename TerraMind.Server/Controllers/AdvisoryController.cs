using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using TerraMind.Server.Application.DTOs;
using TerraMind.Server.Domain.Entities;
using TerraMind.Server.Infrastructure.AI;
using TerraMind.Server.Infrastructure.Persistence;
using TerraMind.Server.Infrastructure.Security;
namespace TerraMind.Server.Controllers;
[ApiController]
[Authorize]
[Route("api/v1/advisory")]
public sealed class AdvisoryController(
    TerraMindDbContext db,
    IPythonAiClient aiClient) : ControllerBase
{
    private Guid GetUserId() =>
        Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
    private bool IsAdmin => User.IsInRole("Admin");
    [HttpPost("generate")]
    [EnableRateLimiting("ai-inference")]
    public async Task<IActionResult> Generate([FromBody] GenerateAdvisoryRequest req, CancellationToken ct)
    {
        var userId = GetUserId();
        var sample = await db.SoilSamples.FirstOrDefaultAsync(s => s.Id == req.SoilSampleId && s.UserId == userId, ct);
        if (sample is null)
            return NotFound(new { error = "SampleNotFound", message = "Soil sample not found." });
        var cleanQuestion = string.IsNullOrWhiteSpace(req.Question) ? null : InputSanitizer.SanitizePlainText(req.Question, 800);
        var soilReq = new AnalyzeSoilRequest
        {
            Nitrogen = sample.Nitrogen,
            Phosphorus = sample.Phosphorus,
            Potassium = sample.Potassium,
            Temperature = sample.Temperature,
            Humidity = sample.Humidity,
            Ph = sample.Ph,
            Rainfall = sample.Rainfall,
            Ec = sample.Ec,
            OrganicCarbon = sample.OrganicCarbon,
            SoilTexture = sample.SoilTexture,
            Season = sample.Season,
            Region = sample.Region,
            Sar = sample.Sar,
            EspPct = sample.EspPct,
            CecCmolKg = sample.CecCmolKg,
            CaCo3Pct = sample.CaCo3Pct,
            ZincMgKg = sample.ZincMgKg,
            IronMgKg = sample.IronMgKg,
            BoronMgKg = sample.BoronMgKg,
            BulkDensityGCm3 = sample.BulkDensityGCm3,
            SoilDepthCm = sample.SoilDepthCm,
            PhMethod = sample.PhMethod,
            PhosphorusMethod = sample.PhosphorusMethod,
            EnvironmentalTelemetry = req.EnvironmentalTelemetry ?? (string.IsNullOrWhiteSpace(sample.EnvironmentalTelemetryJson)
            ? null : JsonSerializer.Deserialize<EnvironmentalTelemetryDto>(sample.EnvironmentalTelemetryJson))
        };
        var envelope = await aiClient.GenerateAdvisoryAsync(soilReq, cleanQuestion, req.Language, req.Currency, ct, req.TargetCrop);
        var adv = envelope.Advisory;
        var report = new AdvisoryReport
        {
            SoilSampleId = sample.Id,
            UserId = userId,
            UserQuestion = cleanQuestion,
            Language = adv.Language,
            EngineMode = adv.EngineMode,
            ModelUsed = adv.ModelUsed,
            EncryptedAdvisoryMarkdown = adv.AdvisoryMarkdown,
            VoiceSummaryText = adv.VoiceSummaryText,
            FertilizerPrescriptionJson = JsonSerializer.Serialize(adv.FertilizerPrescription ?? new { }),
            SalinityAssessmentJson = JsonSerializer.Serialize(adv.SalinityAssessment ?? new { }),
            EconomicRoiJson = JsonSerializer.Serialize(adv.EconomicRoi ?? new { }),
            LiteratureReferencesJson = JsonSerializer.Serialize(adv.LiteratureReferences ?? Array.Empty<object>()),
            McpToolTraceJson = JsonSerializer.Serialize(adv.McpToolTrace ?? Array.Empty<object>())
        };
        db.AdvisoryReports.Add(report);
        await db.SaveChangesAsync(ct);
        return Ok(new
        {
            report.Id,
            report.SoilSampleId,
            report.Language,
            report.EngineMode,
            report.ModelUsed,
            report.UserQuestion,
            advisoryMarkdown = report.EncryptedAdvisoryMarkdown,
            voiceSummaryText = report.VoiceSummaryText,
            fertilizerPrescription = adv.FertilizerPrescription,
            salinityAssessment = adv.SalinityAssessment,
            economicRoi = adv.EconomicRoi,
            literatureReferences = adv.LiteratureReferences,
            mcpToolTrace = adv.McpToolTrace,
            report.CreatedAtUtc
        });
    }
    [HttpGet("sample/{sampleId:guid}")]
    public async Task<IActionResult> ListForSample(Guid sampleId, CancellationToken ct)
    {
        var userId = GetUserId();
        var ownsSample = await db.SoilSamples.AnyAsync(s => s.Id == sampleId && s.UserId == userId, ct);
        if (!ownsSample)
            return NotFound();
        var reports = await db.AdvisoryReports
            .Where(a => a.SoilSampleId == sampleId)
            .OrderByDescending(a => a.CreatedAtUtc)
            .Take(10)
            .ToListAsync(ct);
        return Ok(reports.Select(r => new
        {
            r.Id,
            r.EngineMode,
            r.ModelUsed,
            r.UserQuestion,
            advisoryMarkdown = r.EncryptedAdvisoryMarkdown,
            fertilizerPrescription = JsonSerializer.Deserialize<object>(r.FertilizerPrescriptionJson),
            salinityAssessment = JsonSerializer.Deserialize<object>(r.SalinityAssessmentJson),
            literatureReferences = JsonSerializer.Deserialize<object>(r.LiteratureReferencesJson),
            mcpToolTrace = JsonSerializer.Deserialize<object>(r.McpToolTraceJson),
            r.CreatedAtUtc
        }));
    }
}
