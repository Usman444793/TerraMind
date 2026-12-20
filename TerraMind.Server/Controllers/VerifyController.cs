using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TerraMind.Server.Infrastructure.Persistence;
using TerraMind.Server.Infrastructure.Reporting;
using TerraMind.Server.Infrastructure.Security;

namespace TerraMind.Server.Controllers;

/// <summary>
/// Public non-PII verification endpoint for QR-stamped TerraMind laboratory PDF reports.
/// Allows farmers, banks, and agricultural officers to verify authenticity without exposing private notes or PII.
/// </summary>
[ApiController]
[Route("api/v1/verify")]
public sealed class VerifyController(TerraMindDbContext db) : ControllerBase
{
    [HttpGet("{sampleCode}")]
    [AllowAnonymous]
    public async Task<IActionResult> VerifyReport(string sampleCode, CancellationToken ct)
    {
        var cleanCode = InputSanitizer.SanitizePlainText(sampleCode, 64);
        if (string.IsNullOrWhiteSpace(cleanCode))
            return BadRequest(new { verified = false, message = "Sample code is required." });

        var upperCode = cleanCode.ToUpperInvariant();
        var sample = await db.SoilSamples.AsNoTracking()
            .Where(s => s.SampleCode.ToUpper() == upperCode)
            .OrderByDescending(s => s.CreatedAtUtc)
            .FirstOrDefaultAsync(ct);

        if (sample is null)
            return NotFound(new { verified = false, sampleCode = cleanCode, message = "No matching TerraMind laboratory record found." });

        var checksum = ReportVerificationHelper.ComputeChecksum(sample);
        return Ok(new
        {
            verified = true,
            sampleCode = sample.SampleCode,
            region = sample.Region ?? "Registered Field Plot",
            fertilityClass = sample.FertilityClass,
            soilHealthScore = sample.SoilHealthScore,
            topRecommendedCrop = sample.TopRecommendedCrop,
            qcStatus = sample.QcStatus,
            agronomistApproved = sample.QcStatus == "Expert_Approved",
            ruleEngineVersion = sample.RuleEngineVersion ?? "TM-AGRO-2.0.0",
            sha256Checksum = checksum,
            issuedAtUtc = sample.CreatedAtUtc
        });
    }
}
