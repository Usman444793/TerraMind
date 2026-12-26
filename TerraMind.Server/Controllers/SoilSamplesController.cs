using System.Diagnostics;
using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TerraMind.Server.Application.DTOs;
using TerraMind.Server.Domain.Entities;
using TerraMind.Server.Infrastructure.AI;
using TerraMind.Server.Infrastructure.Observability;
using TerraMind.Server.Infrastructure.Persistence;
using TerraMind.Server.Infrastructure.Reporting;
using TerraMind.Server.Infrastructure.Security;
namespace TerraMind.Server.Controllers;
[ApiController]
[Authorize]
[Route("api/v1/soil-samples")]
public sealed class SoilSamplesController(
    TerraMindDbContext db,
    IPythonAiClient aiClient,
    ISoilReportPdfService pdfService,
    TelemetryMetricsStore? metrics = null,
    IMemoryCache? cache = null,
    UserCacheVersionStore? cacheVersions = null) : ControllerBase
{
    private Guid GetUserId()
    {
        var raw = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.Parse(raw!);
    }
    private bool IsAdmin => User.IsInRole("Admin");
    [HttpPost("analyze")]
    [EnableRateLimiting("ai-inference")]
    public async Task<IActionResult> AnalyzeSoil([FromBody] AnalyzeSoilRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var cleanRegion = InputSanitizer.SanitizePlainText(request.Region, 120);
        var cleanNotes = string.IsNullOrWhiteSpace(request.FieldNotes)
            ? null
            : InputSanitizer.SanitizePlainText(request.FieldNotes, 1200);
        var cleanPlot = string.IsNullOrWhiteSpace(request.PlotIdentifier)
            ? null
            : InputSanitizer.SanitizePlainText(request.PlotIdentifier, 120);
        var sampleCode = string.IsNullOrWhiteSpace(request.SampleCode)
            ? $"TM-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(10000, 99999)}"
            : InputSanitizer.SanitizePlainText(request.SampleCode, 64);
        AiPredictionResponse prediction;
        AiAdvisoryPayload? advisoryPayload = null;
        if (request.GenerateAiAdvisory)
        {
            var envelope = await aiClient.GenerateAdvisoryAsync(request, null, request.Language, request.Currency, ct);
            prediction = envelope.Prediction;
            advisoryPayload = envelope.Advisory;
        }
        else
        {
            prediction = await aiClient.PredictAsync(request, ct);
        }

        var topCrop = prediction.TopCrops.FirstOrDefault() ?? new AiCropCandidate { Crop = "maize", Confidence = 0.5, Rank = 1 };
        var vectorLiteral = prediction.Embedding128d.Length == 128
            ? PgVectorStoreHelper.ToVectorLiteral(prediction.Embedding128d)
            : null;
        var constraintsDiag = ScientificAgronomyEngine.ClassifySoilConstraints(request);
        var diagStateName = constraintsDiag.Payload.TryGetValue("diagnostic_state", out var dsVal) ? dsVal?.ToString() : null;
        if (diagStateName is ("OUT_OF_DOMAIN" or "EXPERT_REVIEW")
            || (constraintsDiag.Payload.TryGetValue("plausibility_blocked", out var pbVal) && pbVal is true))
        {
            metrics?.RecordUnusualLabInput();
        }
        var recStatus = string.IsNullOrWhiteSpace(prediction.RecommendationStatus)
            ? (constraintsDiag.OverallRiskLevel == "Critical" ? "PROVISIONAL_REQUIRES_EXPERT_VERIFICATION" : "STANDARD_BENCHMARK")
            : prediction.RecommendationStatus;
        var reviewRequired = constraintsDiag.HumanReviewRequired || recStatus == "PROVISIONAL_REQUIRES_EXPERT_VERIFICATION";

        var entity = new SoilSample
        {
            UserId = userId,
            SampleCode = sampleCode,
            Region = string.IsNullOrWhiteSpace(cleanRegion) ? null : cleanRegion,
            Nitrogen = request.Nitrogen,
            Phosphorus = request.Phosphorus,
            Potassium = request.Potassium,
            Temperature = request.Temperature,
            Humidity = request.Humidity,
            Ph = request.Ph,
            Rainfall = request.Rainfall,
            Ec = request.Ec,
            OrganicCarbon = request.OrganicCarbon,
            SoilTexture = request.SoilTexture,
            Season = request.Season,
            // Extended Lab Chemistry & Physical Parameters (EXPLICIT NULL = NOT MEASURED)
            Sar = request.Sar,
            EspPct = request.EspPct,
            CecCmolKg = request.CecCmolKg,
            CaCo3Pct = request.CaCo3Pct,
            ZincMgKg = request.ZincMgKg,
            IronMgKg = request.IronMgKg,
            BoronMgKg = request.BoronMgKg,
            SandPct = request.SandPct,
            SiltPct = request.SiltPct,
            ClayPct = request.ClayPct,
            BulkDensityGCm3 = request.BulkDensityGCm3,
            SoilDepthCm = request.SoilDepthCm,
            WaterHoldingCapacityPct = request.WaterHoldingCapacityPct,
            // LIMS Metadata & Governance
            LabName = string.IsNullOrWhiteSpace(request.LabName) ? null : InputSanitizer.SanitizePlainText(request.LabName, 160),
            PhMethod = string.IsNullOrWhiteSpace(request.PhMethod) ? null : InputSanitizer.SanitizePlainText(request.PhMethod, 64),
            PhosphorusMethod = string.IsNullOrWhiteSpace(request.PhosphorusMethod) ? null : InputSanitizer.SanitizePlainText(request.PhosphorusMethod, 64),
            PotassiumMethod = string.IsNullOrWhiteSpace(request.PotassiumMethod) ? null : InputSanitizer.SanitizePlainText(request.PotassiumMethod, 64),
            DataProvenance = string.IsNullOrWhiteSpace(request.DataProvenance) ? "Lab_Entered" : InputSanitizer.SanitizePlainText(request.DataProvenance, 80),
            QcStatus = reviewRequired ? "Flagged_Review_Required" : "Pending_QC",
            RecommendationStatus = recStatus,
            SoilConstraintsJson = JsonSerializer.Serialize(prediction.SoilConstraints ?? constraintsDiag.Payload),
            AgronomistReviewRequired = reviewRequired,
            ModelVersionUsed = "terramind-ml-v4.0.0-global",
            RuleEngineVersion = ScientificAgronomyEngine.RuleEngineVersion,
            EncryptedFieldNotes = cleanNotes,
            EncryptedPlotIdentifier = cleanPlot,
            FertilityClass = prediction.FertilityClass,
            FertilityConfidence = prediction.FertilityConfidence,
            SoilHealthScore = prediction.SoilHealthScore,
            TopRecommendedCrop = topCrop.Crop,
            TopCropConfidence = topCrop.Confidence,
            TopCropsJson = JsonSerializer.Serialize(prediction.TopCrops),
            FertilityProbabilitiesJson = JsonSerializer.Serialize(prediction.FertilityProbabilities),
            ShapCropJson = JsonSerializer.Serialize(prediction.ShapCropAttributions),
            ShapFertilityJson = JsonSerializer.Serialize(prediction.ShapFertilityAttributions),
            ModelMetadataJson = JsonSerializer.Serialize(prediction.ModelMetadata),
            EnvironmentalTelemetryJson = request.EnvironmentalTelemetry is null
                ? null
                : JsonSerializer.Serialize(request.EnvironmentalTelemetry),
            EmbeddingVectorLiteral = vectorLiteral
        };
        db.SoilSamples.Add(entity);
        AdvisoryReport? savedAdvisory = null;
        if (advisoryPayload is not null)
        {
            savedAdvisory = new AdvisoryReport
            {
                SoilSampleId = entity.Id,
                UserId = userId,
                Language = advisoryPayload.Language,
                EngineMode = advisoryPayload.EngineMode,
                ModelUsed = advisoryPayload.ModelUsed,
                EncryptedAdvisoryMarkdown = advisoryPayload.AdvisoryMarkdown,
                VoiceSummaryText = advisoryPayload.VoiceSummaryText,
                FertilizerPrescriptionJson = JsonSerializer.Serialize(advisoryPayload.FertilizerPrescription ?? new { }),
                SalinityAssessmentJson = JsonSerializer.Serialize(advisoryPayload.SalinityAssessment ?? new { }),
                EconomicRoiJson = JsonSerializer.Serialize(advisoryPayload.EconomicRoi ?? new { }),
                LiteratureReferencesJson = JsonSerializer.Serialize(advisoryPayload.LiteratureReferences ?? Array.Empty<object>()),
                McpToolTraceJson = JsonSerializer.Serialize(advisoryPayload.McpToolTrace ?? Array.Empty<object>())
            };
            db.AdvisoryReports.Add(savedAdvisory);
        }
        db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            EventType = "SOIL_SAMPLE_ANALYZED",
            Severity = "Info",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            ResourcePath = Request.Path.ToString(),
            StatusCode = 201,
            Details = $"Analyzed sample {entity.SampleCode}: {entity.FertilityClass} -> {entity.TopRecommendedCrop}"
        });
        var dbSw = Stopwatch.StartNew();
        await db.SaveChangesAsync(ct);
        dbSw.Stop();
        metrics?.RecordDbQuery(dbSw.Elapsed.TotalMilliseconds);
        cacheVersions?.InvalidateUser(userId);
        await PgVectorStoreHelper.UpsertVectorAsync(db, entity.Id, vectorLiteral, ct);
        return CreatedAtAction(nameof(GetById), new { id = entity.Id }, MapSampleDetail(entity, savedAdvisory));
    }
    [HttpPost("batch-csv")]
    [EnableRateLimiting("ai-inference")]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> BatchUploadCsv(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "EmptyFile", message = "Please upload a valid CSV file." });
        if (!file.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { error = "InvalidFileType", message = "Only .csv files are accepted." });
        var userId = GetUserId();
        var createdSamples = new List<object>();
        var skippedRows = new List<string>();
        using var reader = new StreamReader(file.OpenReadStream());
        var headerLine = await reader.ReadLineAsync(ct);
        if (string.IsNullOrWhiteSpace(headerLine))
            return BadRequest(new { error = "MissingHeader", message = "CSV header row is missing." });
        var headers = headerLine.Split(',').Select(h => h.Trim().ToLowerInvariant()).ToList();
        int idxN = headers.IndexOf("n");
        int idxP = headers.IndexOf("p");
        int idxK = headers.IndexOf("k");
        int idxTemp = headers.IndexOf("temperature");
        int idxHum = headers.IndexOf("humidity");
        int idxPh = headers.IndexOf("ph");
        int idxRain = headers.IndexOf("rainfall");
        if (new[] { idxN, idxP, idxK, idxTemp, idxHum, idxPh, idxRain }.Any(i => i < 0))
        {
            return BadRequest(new
            {
                error = "InvalidSchema",
                message = "CSV must contain columns: N, P, K, temperature, humidity, ph, rainfall."
            });
        }
        int idxEc = headers.IndexOf("ec");
        int idxOc = headers.IndexOf("organic_carbon");
        int idxTex = headers.IndexOf("soil_texture");
        int idxSeason = headers.IndexOf("season");
        int idxRegion = headers.IndexOf("region");
        int rowNum = 1;
        while (createdSamples.Count < 100 && (await reader.ReadLineAsync(ct)) is { } line)
        {
            rowNum++;
            if (string.IsNullOrWhiteSpace(line)) continue;
            var cols = line.Split(',');
            try
            {
                double ReadNum(int idx, double def = 0) =>
                    idx >= 0 && idx < cols.Length && double.TryParse(cols[idx].Trim(), CultureInfo.InvariantCulture, out var v) ? v : def;
                string ReadStr(int idx, string def) =>
                    idx >= 0 && idx < cols.Length && !string.IsNullOrWhiteSpace(cols[idx]) ? InputSanitizer.SanitizePlainText(cols[idx], 80) : def;
                var req = new AnalyzeSoilRequest
                {
                    Nitrogen = Math.Clamp(ReadNum(idxN), 0, 400),
                    Phosphorus = Math.Clamp(ReadNum(idxP), 0, 300),
                    Potassium = Math.Clamp(ReadNum(idxK), 0, 400),
                    Temperature = Math.Clamp(ReadNum(idxTemp, 25), -10, 60),
                    Humidity = Math.Clamp(ReadNum(idxHum, 70), 0, 100),
                    Ph = Math.Clamp(ReadNum(idxPh, 6.7), 2.5, 11.5),
                    Rainfall = Math.Clamp(ReadNum(idxRain, 120), 0, 5000),
                    Ec = Math.Clamp(ReadNum(idxEc, 1.2), 0, 25),
                    OrganicCarbon = Math.Clamp(ReadNum(idxOc, 0.75), 0, 10),
                    SoilTexture = ReadStr(idxTex, "Loamy"),
                    Season = ReadStr(idxSeason, "Kharif"),
                    Region = ReadStr(idxRegion, "Batch CSV Import"),
                    GenerateAiAdvisory = false
                };
                var pred = await aiClient.PredictAsync(req, ct);
                var topCrop = pred.TopCrops.First();
                var vecLiteral = pred.Embedding128d.Length == 128
                    ? PgVectorStoreHelper.ToVectorLiteral(pred.Embedding128d)
                    : null;
                var entity = new SoilSample
                {
                    UserId = userId,
                    SampleCode = $"TM-CSV-{DateTime.UtcNow:yyyyMMdd}-{rowNum:D3}-{Random.Shared.Next(100, 999)}",
                    Region = req.Region,
                    Nitrogen = req.Nitrogen,
                    Phosphorus = req.Phosphorus,
                    Potassium = req.Potassium,
                    Temperature = req.Temperature,
                    Humidity = req.Humidity,
                    Ph = req.Ph,
                    Rainfall = req.Rainfall,
                    Ec = req.Ec,
                    OrganicCarbon = req.OrganicCarbon,
                    SoilTexture = req.SoilTexture,
                    Season = req.Season,
                    FertilityClass = pred.FertilityClass,
                    FertilityConfidence = pred.FertilityConfidence,
                    SoilHealthScore = pred.SoilHealthScore,
                    TopRecommendedCrop = topCrop.Crop,
                    TopCropConfidence = topCrop.Confidence,
                    TopCropsJson = JsonSerializer.Serialize(pred.TopCrops),
                    FertilityProbabilitiesJson = JsonSerializer.Serialize(pred.FertilityProbabilities),
                    ShapCropJson = JsonSerializer.Serialize(pred.ShapCropAttributions),
                    ShapFertilityJson = JsonSerializer.Serialize(pred.ShapFertilityAttributions),
                    ModelMetadataJson = JsonSerializer.Serialize(pred.ModelMetadata),
                    EmbeddingVectorLiteral = vecLiteral
                };
                db.SoilSamples.Add(entity);
                createdSamples.Add(new
                {
                    id = entity.Id,
                    sampleCode = entity.SampleCode,
                    region = entity.Region,
                    fertilityClass = entity.FertilityClass,
                    soilHealthScore = entity.SoilHealthScore,
                    topRecommendedCrop = entity.TopRecommendedCrop,
                    topCropConfidence = entity.TopCropConfidence,
                    ph = entity.Ph,
                    ec = entity.Ec
                });
            }
            catch (Exception ex)
            {
                skippedRows.Add($"Row {rowNum}: {ex.Message}");
            }
        }
        await db.SaveChangesAsync(ct);
        cacheVersions?.InvalidateUser(userId);
        await PgVectorStoreHelper.SyncAllMissingVectorsAsync(db, ct);

        return Ok(new
        {
            processedCount = createdSamples.Count,
            skippedCount = skippedRows.Count,
            skippedRows,
            samples = createdSamples
        });
    }
    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? search = null,
        [FromQuery] string? fertilityClass = null,
        [FromQuery] string? season = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var userId = GetUserId();
        var userVer = cacheVersions?.GetVersion(userId) ?? 0L;
        var listCacheKey = $"soil:list:{userId}:v{userVer}:{page}:{pageSize}:{search?.Trim().ToLowerInvariant()}:{fertilityClass?.Trim()}:{season?.Trim()}";
        if (cache is not null && cache.TryGetValue(listCacheKey, out object? cachedList) && cachedList is not null)
        {
            metrics?.RecordCacheAccess(hit: true);
            return Ok(cachedList);
        }
        metrics?.RecordCacheAccess(hit: false);
        var dbSw = Stopwatch.StartNew();
        IQueryable<SoilSample> query = db.SoilSamples.AsNoTracking()
            .Where(s => s.UserId == userId);
        if (!string.IsNullOrWhiteSpace(fertilityClass))
        {
            var fc = InputSanitizer.SanitizePlainText(fertilityClass, 64);
            query = query.Where(s => s.FertilityClass == fc);
        }
        if (!string.IsNullOrWhiteSpace(season))
        {
            var sn = InputSanitizer.SanitizePlainText(season, 40);
            query = query.Where(s => s.Season == sn);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = InputSanitizer.SanitizePlainText(search, 80).ToLowerInvariant();
            query = query.Where(s =>
                s.SampleCode.ToLower().Contains(q)
                || s.TopRecommendedCrop.ToLower().Contains(q)
                || (s.Region != null && s.Region.ToLower().Contains(q)));
        }
        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(s => s.CreatedAtUtc)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(s => new
            {
                s.Id,
                s.SampleCode,
                s.Region,
                s.Nitrogen,
                s.Phosphorus,
                s.Potassium,
                s.Ph,
                s.Ec,
                s.OrganicCarbon,
                s.SoilTexture,
                s.Season,
                s.FertilityClass,
                s.FertilityConfidence,
                s.SoilHealthScore,
                s.TopRecommendedCrop,
                s.TopCropConfidence,
                s.CreatedAtUtc
            })
            .ToListAsync(ct);
        dbSw.Stop();
        metrics?.RecordDbQuery(dbSw.Elapsed.TotalMilliseconds);
        var payload = new { total, page, pageSize, items };
        cache?.Set(listCacheKey, (object)payload, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2),
            Size = 4
        });
        return Ok(payload);
    }
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        var userVer = cacheVersions?.GetVersion(userId) ?? 0L;
        var itemCacheKey = $"soil:item:{userId}:v{userVer}:{id}";
        if (cache is not null && cache.TryGetValue(itemCacheKey, out object? cachedItem) && cachedItem is not null)
        {
            metrics?.RecordCacheAccess(hit: true);
            return Ok(cachedItem);
        }
        metrics?.RecordCacheAccess(hit: false);
        var sample = await db.SoilSamples
            .Include(s => s.AdvisoryReports.OrderByDescending(a => a.CreatedAtUtc).Take(3))
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, ct);
        if (sample is null)
            return NotFound(new { error = "NotFound", message = "Soil sample not found." });
        var detail = MapSampleDetail(sample, sample.AdvisoryReports.FirstOrDefault());
        cache?.Set(itemCacheKey, detail, new MemoryCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2),
            Size = 2
        });
        return Ok(detail);
    }
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        var sample = await db.SoilSamples
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, ct);
        if (sample is null)
            return NotFound();
        db.SoilSamples.Remove(sample);
        await db.SaveChangesAsync(ct);
        cacheVersions?.InvalidateUser(userId);
        return NoContent();
    }
    [HttpGet("{id:guid}/similar")]
    public async Task<IActionResult> FindSimilarSoilProfiles(Guid id, [FromQuery] int topK = 5, CancellationToken ct = default)
    {
        topK = Math.Clamp(topK, 1, 15);
        var userId = GetUserId();
        var anchor = await db.SoilSamples.AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, ct);
        if (anchor is null || string.IsNullOrWhiteSpace(anchor.EmbeddingVectorLiteral))
            return NotFound();
        var (engine, matches) = await PgVectorStoreHelper.SearchSimilarAsync(
            db, userId, anchor.EmbeddingVectorLiteral, anchor.Id, topK, ct);
        return Ok(new { engine, dimensions = 128, anchorId = id, matches });
    }
    [HttpPost("vector-search")]
    [EnableRateLimiting("ai-inference")]
    public async Task<IActionResult> VectorSearch([FromBody] VectorSearchRequest req, CancellationToken ct)
    {
        var userId = GetUserId();
        var probe = new AnalyzeSoilRequest
        {
            Nitrogen = req.Nitrogen,
            Phosphorus = req.Phosphorus,
            Potassium = req.Potassium,
            Temperature = req.Temperature,
            Humidity = req.Humidity,
            Ph = req.Ph,
            Rainfall = req.Rainfall,
            Ec = req.Ec,
            OrganicCarbon = req.OrganicCarbon,
            SoilTexture = req.SoilTexture,
            Season = req.Season,
            GenerateAiAdvisory = false
        };
        var pred = await aiClient.PredictAsync(probe, ct);
        var literal = PgVectorStoreHelper.ToVectorLiteral(pred.Embedding128d);
        var (engine, matches) = await PgVectorStoreHelper.SearchSimilarAsync(db, userId, literal, null, req.TopK, ct);
        return Ok(new { engine, dimensions = 128, matches });
    }
    [HttpGet("{id:guid}/report.pdf")]
    public async Task<IActionResult> DownloadPdfReport(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        var sample = await db.SoilSamples
            .Include(s => s.AdvisoryReports.OrderByDescending(a => a.CreatedAtUtc).Take(1))
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, ct);
        if (sample is null)
            return NotFound();
        var pdfBytes = pdfService.GenerateSoilReportPdf(sample, sample.AdvisoryReports.FirstOrDefault());
        return File(pdfBytes, "application/pdf", $"TerraMind-Report-{sample.SampleCode}.pdf");
    }

    [HttpGet("{id:guid}/audit-bundle")]
    public async Task<IActionResult> ExportReproducibleAuditBundle(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        var sample = await db.SoilSamples
            .AsNoTracking()
            .Include(s => s.AdvisoryReports.OrderByDescending(a => a.CreatedAtUtc).Take(1))
            .FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, ct);
        if (sample is null)
            return NotFound(new { error = "NotFound", message = "Soil sample not found." });

        var latestAdv = sample.AdvisoryReports.FirstOrDefault();
        var gitCommit = Environment.GetEnvironmentVariable("RENDER_GIT_COMMIT")
            ?? Environment.GetEnvironmentVariable("TERRAMIND_BUILD_COMMIT")
            ?? Environment.GetEnvironmentVariable("GIT_COMMIT")
            ?? "local";
        if (gitCommit.Length > 12) gitCommit = gitCommit[..12];

        var auditPayload = new
        {
            audit_schema_version = "TM-AUDIT-BUNDLE-4.0.0",
            exported_at_utc = DateTime.UtcNow,
            sample_id = sample.Id,
            sample_code = sample.SampleCode,
            recommendation_timestamp_utc = sample.CreatedAtUtc,
            provenance = new
            {
                git_commit = gitCommit,
                release_tag = Environment.GetEnvironmentVariable("TERRAMIND_RELEASE_TAG") ?? "v4.0.0-production-intelligence",
                model_version_used = sample.ModelVersionUsed,
                rule_engine_version = sample.RuleEngineVersion,
                crop_kb_version = EcoCropSqiEngine.CropKbVersion,
                governance_version = "TM-GOV-3.3.0",
                price_table_version = ScientificAgronomyEngine.PriceTableVersion,
                data_provenance = sample.DataProvenance,
                lab_name = sample.LabName,
                qc_status = sample.QcStatus,
                agronomist_review_required = sample.AgronomistReviewRequired,
                approved_at_utc = sample.ApprovedAtUtc
            },
            measured_laboratory_inputs = new
            {
                region = sample.Region,
                soil_texture = sample.SoilTexture,
                season = sample.Season,
                nitrogen_kg_ha = sample.Nitrogen,
                phosphorus_kg_ha = sample.Phosphorus,
                potassium_kg_ha = sample.Potassium,
                ph = sample.Ph,
                ph_method = sample.PhMethod ?? "Unspecified (Assumed H2O)",
                ec_dsm = sample.Ec,
                organic_carbon_pct = sample.OrganicCarbon,
                temperature_c = sample.Temperature,
                humidity_pct = sample.Humidity,
                rainfall_mm = sample.Rainfall,
                sar = sample.Sar,
                esp_pct = sample.EspPct,
                cec_cmol_kg = sample.CecCmolKg,
                caco3_pct = sample.CaCo3Pct,
                zinc_mg_kg = sample.ZincMgKg,
                iron_mg_kg = sample.IronMgKg,
                boron_mg_kg = sample.BoronMgKg,
                sand_pct = sample.SandPct,
                silt_pct = sample.SiltPct,
                clay_pct = sample.ClayPct,
                bulk_density_g_cm3 = sample.BulkDensityGCm3,
                soil_depth_cm = sample.SoilDepthCm,
                phosphorus_method = sample.PhosphorusMethod ?? "Unspecified (Assumed Olsen)",
                potassium_method = sample.PotassiumMethod ?? "Unspecified"
            },
            diagnostic_and_threshold_trace = new
            {
                fertility_class = sample.FertilityClass,
                fertility_confidence = sample.FertilityConfidence,
                soil_health_score = sample.SoilHealthScore,
                recommendation_status = sample.RecommendationStatus,
                soil_constraints_and_uncertainty = string.IsNullOrWhiteSpace(sample.SoilConstraintsJson)
                    ? null
                    : JsonSerializer.Deserialize<object>(sample.SoilConstraintsJson),
                environmental_telemetry_separate = string.IsNullOrWhiteSpace(sample.EnvironmentalTelemetryJson)
                    ? null
                    : JsonSerializer.Deserialize<object>(sample.EnvironmentalTelemetryJson)
            },
            crop_eligibility_and_rankings = JsonSerializer.Deserialize<object>(sample.TopCropsJson),
            shap_explanations = new
            {
                crop_attributions = JsonSerializer.Deserialize<object>(sample.ShapCropJson),
                fertility_attributions = JsonSerializer.Deserialize<object>(sample.ShapFertilityJson)
            },
            model_metadata = JsonSerializer.Deserialize<object>(sample.ModelMetadataJson),
            advisory_trace = latestAdv is null ? null : new
            {
                latestAdv.Language,
                latestAdv.EngineMode,
                latestAdv.ModelUsed,
                fertilizer_prescription = JsonSerializer.Deserialize<object>(latestAdv.FertilizerPrescriptionJson),
                salinity_assessment = JsonSerializer.Deserialize<object>(latestAdv.SalinityAssessmentJson),
                mcp_tool_trace = JsonSerializer.Deserialize<object>(latestAdv.McpToolTraceJson)
            },
            verify_report_url = $"/verify/{Uri.EscapeDataString(sample.SampleCode)}"
        };

        var canonicalJson = JsonSerializer.Serialize(auditPayload);
        var bundleHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonicalJson))).ToLowerInvariant();

        var envelope = new
        {
            bundle_integrity_sha256 = bundleHash,
            integrity_note = "SHA-256 computed over canonical JSON of 'record'; any post-export alteration invalidates this checksum.",
            record = auditPayload
        };
        Response.Headers["X-TerraMind-Audit-SHA256"] = bundleHash;
        return Ok(envelope);
    }
    private static object MapSampleDetail(SoilSample s, AdvisoryReport? latestAdvisory) => new
    {
        s.Id,
        s.SampleCode,
        s.Region,
        s.Nitrogen,
        s.Phosphorus,
        s.Potassium,
        s.Temperature,
        s.Humidity,
        s.Ph,
        s.Rainfall,
        s.Ec,
        s.OrganicCarbon,
        s.SoilTexture,
        s.Season,
        fieldNotes = s.EncryptedFieldNotes,
        plotIdentifier = s.EncryptedPlotIdentifier,
        s.FertilityClass,
        s.FertilityConfidence,
        s.SoilHealthScore,
        s.TopRecommendedCrop,
        s.TopCropConfidence,
        topCrops = JsonSerializer.Deserialize<object>(s.TopCropsJson),
        fertilityProbabilities = JsonSerializer.Deserialize<object>(s.FertilityProbabilitiesJson),
        shapCropAttributions = JsonSerializer.Deserialize<object>(s.ShapCropJson),
        shapFertilityAttributions = JsonSerializer.Deserialize<object>(s.ShapFertilityJson),
        modelMetadata = JsonSerializer.Deserialize<object>(s.ModelMetadataJson),
        soilConstraints = string.IsNullOrWhiteSpace(s.SoilConstraintsJson)
            ? null
            : JsonSerializer.Deserialize<object>(s.SoilConstraintsJson),
        environmentalTelemetry = string.IsNullOrWhiteSpace(s.EnvironmentalTelemetryJson)
            ? null
            : JsonSerializer.Deserialize<object>(s.EnvironmentalTelemetryJson),
        extendedLabChemistry = new
        {
            s.Sar,
            s.EspPct,
            s.CecCmolKg,
            s.CaCo3Pct,
            s.ZincMgKg,
            s.IronMgKg,
            s.BoronMgKg,
            s.SandPct,
            s.SiltPct,
            s.ClayPct,
            s.BulkDensityGCm3,
            s.SoilDepthCm,
            s.WaterHoldingCapacityPct,
            s.LabName,
            s.PhMethod,
            s.PhosphorusMethod,
            s.PotassiumMethod,
            s.DataProvenance
        },
        s.QcStatus,
        s.RecommendationStatus,
        s.AgronomistReviewRequired,
        s.AgronomistApprovalNotes,
        s.ApprovedAtUtc,
        s.ModelVersionUsed,
        s.RuleEngineVersion,
        s.CreatedAtUtc,
        latestAdvisory = latestAdvisory is null ? null : new
        {
            latestAdvisory.Id,
            latestAdvisory.Language,
            latestAdvisory.EngineMode,
            latestAdvisory.ModelUsed,
            latestAdvisory.UserQuestion,
            advisoryMarkdown = latestAdvisory.EncryptedAdvisoryMarkdown,
            voiceSummaryText = latestAdvisory.VoiceSummaryText,
            fertilizerPrescription = JsonSerializer.Deserialize<object>(latestAdvisory.FertilizerPrescriptionJson),
            salinityAssessment = JsonSerializer.Deserialize<object>(latestAdvisory.SalinityAssessmentJson),
            economicRoi = JsonSerializer.Deserialize<object>(latestAdvisory.EconomicRoiJson),
            literatureReferences = JsonSerializer.Deserialize<object>(latestAdvisory.LiteratureReferencesJson),
            mcpToolTrace = JsonSerializer.Deserialize<object>(latestAdvisory.McpToolTraceJson),
            latestAdvisory.CreatedAtUtc
        }
    };

    /// <summary>
    /// LIMS Human-in-the-Loop Agronomist Sign-Off for high-risk, OOD, or laboratory QC soil samples.
    /// </summary>
    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> ApproveSample(Guid id, [FromBody] AgronomistApprovalRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var sample = await db.SoilSamples.FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, ct);
        if (sample is null) return NotFound();

        sample.QcStatus = request.QcStatus;
        sample.AgronomistApprovalNotes = string.IsNullOrWhiteSpace(request.Notes)
            ? null
            : InputSanitizer.SanitizePlainText(request.Notes, 1000);
        sample.ApprovedByUserId = userId;
        sample.ApprovedAtUtc = DateTime.UtcNow;
        if (request.QcStatus == "Expert_Approved")
            sample.AgronomistReviewRequired = false;

        db.AuditLogs.Add(new AuditLog
        {
            UserId = userId,
            EventType = "LIMS_AGRONOMIST_SIGNOFF",
            Severity = "Info",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            ResourcePath = Request.Path.ToString(),
            StatusCode = 200,
            Details = $"Sample {sample.SampleCode} updated to QC={sample.QcStatus}"
        });
        await db.SaveChangesAsync(ct);
        cacheVersions?.InvalidateUser(userId);

        return Ok(new
        {
            sample.Id,
            sample.SampleCode,
            sample.QcStatus,
            sample.AgronomistReviewRequired,
            sample.AgronomistApprovalNotes,
            sample.ApprovedAtUtc
        });
    }

    /// <summary>
    /// Recommendation Tracking & Real Field Outcome Monitoring Feedback Loop.
    /// Records actual crop planted, fertilizer applied, input cost, and harvested yield for empirical model validation.
    /// </summary>
    [HttpPost("{id:guid}/feedback")]
    public async Task<IActionResult> RecordOutcomeFeedback(Guid id, [FromBody] RecordOutcomeFeedbackRequest request, CancellationToken ct)
    {
        var userId = GetUserId();
        var sample = await db.SoilSamples.FirstOrDefaultAsync(s => s.Id == id && s.UserId == userId, ct);
        if (sample is null) return NotFound();

        // Auto-resolve predicted yield (t/ha) from latest advisory ROI if not explicitly provided
        double? predictedYield = request.PredictedYieldTHa;
        if (!predictedYield.HasValue)
        {
            var latestAdv = await db.AdvisoryReports.AsNoTracking()
                .Where(a => a.SoilSampleId == sample.Id)
                .OrderByDescending(a => a.CreatedAtUtc)
                .FirstOrDefaultAsync(ct);
            if (latestAdv is not null && !string.IsNullOrWhiteSpace(latestAdv.EconomicRoiJson))
            {
                try
                {
                    using var doc = JsonDocument.Parse(latestAdv.EconomicRoiJson);
                    if (doc.RootElement.TryGetProperty("crop_profit_rankings", out var rankings)
                        && rankings.ValueKind == JsonValueKind.Array
                        && rankings.GetArrayLength() > 0)
                    {
                        var first = rankings[0];
                        if (first.TryGetProperty("expected_yield_t_ha", out var yEl) && yEl.TryGetDouble(out var yVal))
                            predictedYield = Math.Round(yVal, 2);
                    }
                }
                catch { /* ignore optional ROI parse */ }
            }
        }

        var feedback = new RecommendationFeedback
        {
            SoilSampleId = sample.Id,
            UserId = userId,
            FollowedRecommendation = request.FollowedRecommendation,
            ActualCropPlanted = string.IsNullOrWhiteSpace(request.ActualCropPlanted)
                ? null
                : InputSanitizer.SanitizePlainText(request.ActualCropPlanted, 80),
            ActualUreaKgHa = request.ActualUreaKgHa,
            ActualDapKgHa = request.ActualDapKgHa,
            ActualMopKgHa = request.ActualMopKgHa,
            ActualAmendmentTonsHa = request.ActualAmendmentTonsHa,
            ActualInputCostPerHa = request.ActualInputCostPerHa,
            ActualHarvestedYieldTHa = request.ActualHarvestedYieldTHa,
            PredictedYieldTHa = predictedYield,
            PostSeasonPh = request.PostSeasonPh,
            PostSeasonEc = request.PostSeasonEc,
            PostSeasonEspPct = request.PostSeasonEspPct,
            AgronomistVerdict = string.IsNullOrWhiteSpace(request.AgronomistVerdict) ? "Pending" : request.AgronomistVerdict,
            Currency = request.Currency,
            EncryptedOutcomeNotes = string.IsNullOrWhiteSpace(request.OutcomeNotes)
                ? null
                : InputSanitizer.SanitizePlainText(request.OutcomeNotes, 1200)
        };
        db.RecommendationFeedbacks.Add(feedback);
        await db.SaveChangesAsync(ct);
        cacheVersions?.InvalidateUser(userId);

        return Created($"/api/v1/soil-samples/{id}/feedback", new
        {
            feedback.Id,
            feedback.SoilSampleId,
            feedback.FollowedRecommendation,
            feedback.ActualCropPlanted,
            feedback.ActualHarvestedYieldTHa,
            feedback.PredictedYieldTHa,
            feedback.PostSeasonPh,
            feedback.PostSeasonEc,
            feedback.PostSeasonEspPct,
            feedback.AgronomistVerdict,
            feedback.ActualInputCostPerHa,
            feedback.Currency,
            outcomeNotes = feedback.EncryptedOutcomeNotes,
            feedback.VerificationStatus,
            feedback.RecordedAtUtc
        });
    }

    [HttpGet("{id:guid}/feedback")]
    public async Task<IActionResult> GetOutcomeFeedbacks(Guid id, CancellationToken ct)
    {
        var userId = GetUserId();
        var owns = await db.SoilSamples.AsNoTracking().AnyAsync(s => s.Id == id && s.UserId == userId, ct);
        if (!owns) return NotFound();

        var items = await db.RecommendationFeedbacks.AsNoTracking()
            .Where(f => f.SoilSampleId == id)
            .OrderByDescending(f => f.RecordedAtUtc)
            .Select(f => new
            {
                f.Id,
                f.FollowedRecommendation,
                f.ActualCropPlanted,
                f.ActualUreaKgHa,
                f.ActualDapKgHa,
                f.ActualMopKgHa,
                f.ActualInputCostPerHa,
                f.ActualHarvestedYieldTHa,
                f.PredictedYieldTHa,
                f.PostSeasonPh,
                f.PostSeasonEc,
                f.PostSeasonEspPct,
                f.AgronomistVerdict,
                f.Currency,
                outcomeNotes = f.EncryptedOutcomeNotes,
                f.VerificationStatus,
                f.RecordedAtUtc
            })
            .ToListAsync(ct);

        return Ok(new { sampleId = id, count = items.Count, items });
    }

    /// <summary>
    /// Phase 5 Empirical Field-Outcome &amp; Calibration Metrics: computes live MAE, RMSE, Top-1/Top-3 match rate,
    /// Agronomist agreement, Brier Score, ECE, and post-season salinity/pH recovery strictly from logged field records.
    /// </summary>
    [HttpGet("validation-metrics")]
    public async Task<IActionResult> GetFieldValidationMetrics(CancellationToken ct)
    {
        var userId = GetUserId();
        var rows = await db.RecommendationFeedbacks.AsNoTracking()
            .Include(f => f.SoilSample)
            .Where(f => f.UserId == userId && f.SoilSample.UserId == userId)
            .OrderByDescending(f => f.RecordedAtUtc)
            .ToListAsync(ct);

        int total = rows.Count;
        var yieldErrors = new List<double>();
        var signedYieldErrors = new List<double>();
        int top1Hits = 0, top3Hits = 0, cropEvalCount = 0;
        int adoptedCount = rows.Count(r => r.FollowedRecommendation);
        var agroScores = new List<(double Prob, double Target)>();
        var ecDeltas = new List<double>();
        var phDeltas = new List<double>();

        foreach (var r in rows)
        {
            if (r.ActualHarvestedYieldTHa.HasValue && r.PredictedYieldTHa.HasValue)
            {
                double diff = r.ActualHarvestedYieldTHa.Value - r.PredictedYieldTHa.Value;
                yieldErrors.Add(Math.Abs(diff));
                signedYieldErrors.Add(diff);
            }
            if (!string.IsNullOrWhiteSpace(r.ActualCropPlanted))
            {
                cropEvalCount++;
                var actualNorm = r.ActualCropPlanted.Trim().ToLowerInvariant();
                if (actualNorm == (r.SoilSample.TopRecommendedCrop ?? "").Trim().ToLowerInvariant())
                    top1Hits++;
                bool inTop3 = actualNorm == (r.SoilSample.TopRecommendedCrop ?? "").Trim().ToLowerInvariant();
                if (!inTop3 && !string.IsNullOrWhiteSpace(r.SoilSample.TopCropsJson))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(r.SoilSample.TopCropsJson);
                        if (doc.RootElement.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var el in doc.RootElement.EnumerateArray())
                            {
                                if (el.TryGetProperty("crop", out var cEl)
                                    && string.Equals(cEl.GetString()?.Trim(), actualNorm, StringComparison.OrdinalIgnoreCase))
                                {
                                    inTop3 = true;
                                    break;
                                }
                            }
                        }
                    }
                    catch { /* ignore malformed legacy json */ }
                }
                if (inTop3) top3Hits++;
            }
            if (!string.Equals(r.AgronomistVerdict, "Pending", StringComparison.OrdinalIgnoreCase))
            {
                double target = r.AgronomistVerdict.Equals("Agreed", StringComparison.OrdinalIgnoreCase) ? 1.0
                    : r.AgronomistVerdict.Equals("Partially_Agreed", StringComparison.OrdinalIgnoreCase) ? 0.5
                    : 0.0;
                double prob = Math.Clamp(r.SoilSample.FertilityConfidence, 0.05, 0.99);
                agroScores.Add((prob, target));
            }
            if (r.PostSeasonEc.HasValue) ecDeltas.Add(r.PostSeasonEc.Value - r.SoilSample.Ec);
            if (r.PostSeasonPh.HasValue) phDeltas.Add(r.PostSeasonPh.Value - r.SoilSample.Ph);
        }

        double? yieldMae = yieldErrors.Count > 0 ? Math.Round(yieldErrors.Average(), 3) : null;
        double? yieldRmse = yieldErrors.Count > 0 ? Math.Round(Math.Sqrt(yieldErrors.Select(e => e * e).Average()), 3) : null;
        double? yieldBias = signedYieldErrors.Count > 0 ? Math.Round(signedYieldErrors.Average(), 3) : null;
        double? brierScore = agroScores.Count > 0
            ? Math.Round(agroScores.Select(x => Math.Pow(x.Prob - x.Target, 2)).Average(), 4)
            : null;
        double? ece = null;
        if (agroScores.Count > 0)
        {
            double eceSum = 0.0;
            for (int b = 0; b < 5; b++)
            {
                double lo = b * 0.2, hi = (b + 1) * 0.2 + (b == 4 ? 0.01 : 0.0);
                var bin = agroScores.Where(x => x.Prob >= lo && x.Prob < hi).ToList();
                if (bin.Count > 0)
                    eceSum += ((double)bin.Count / agroScores.Count) * Math.Abs(bin.Average(x => x.Prob) - bin.Average(x => x.Target));
            }
            ece = Math.Round(eceSum, 4);
        }

        return Ok(new
        {
            totalOutcomesLogged = total,
            yieldComparisonPairs = yieldErrors.Count,
            yieldMaeTHa = yieldMae,
            yieldRmseTHa = yieldRmse,
            meanYieldBiasTHa = yieldBias,
            cropEvaluatedCount = cropEvalCount,
            top1CropMatchRatePct = cropEvalCount > 0 ? Math.Round(100.0 * top1Hits / cropEvalCount, 1) : (double?)null,
            top3CropMatchRatePct = cropEvalCount > 0 ? Math.Round(100.0 * top3Hits / cropEvalCount, 1) : (double?)null,
            recommendationAdoptionRatePct = total > 0 ? Math.Round(100.0 * adoptedCount / total, 1) : (double?)null,
            agronomistReviewedCount = agroScores.Count,
            agronomistAgreementRatePct = agroScores.Count > 0 ? Math.Round(100.0 * agroScores.Average(x => x.Target), 1) : (double?)null,
            brierScore,
            expectedCalibrationError = ece,
            postSeasonSoilRetestCount = Math.Max(ecDeltas.Count, phDeltas.Count),
            meanPostSeasonEcDeltaDsM = ecDeltas.Count > 0 ? Math.Round(ecDeltas.Average(), 2) : (double?)null,
            meanPostSeasonPhDelta = phDeltas.Count > 0 ? Math.Round(phDeltas.Average(), 2) : (double?)null,
            ruleEngineVersion = ScientificAgronomyEngine.RuleEngineVersion,
            cropKbVersion = EcoCropSqiEngine.CropKbVersion,
            recentOutcomes = rows.Take(10).Select(r => new
            {
                r.Id,
                r.SoilSampleId,
                sampleCode = r.SoilSample.SampleCode,
                region = r.SoilSample.Region,
                predictedCrop = r.SoilSample.TopRecommendedCrop,
                r.ActualCropPlanted,
                r.PredictedYieldTHa,
                r.ActualHarvestedYieldTHa,
                baselineEc = r.SoilSample.Ec,
                r.PostSeasonEc,
                baselinePh = r.SoilSample.Ph,
                r.PostSeasonPh,
                r.PostSeasonEspPct,
                r.AgronomistVerdict,
                r.FollowedRecommendation,
                r.RecordedAtUtc
            })
        });
    }

    /// <summary>
    /// CSV-injection-safe export of empirical field outcomes for university / professor statistical evaluation.
    /// </summary>
    [HttpGet("validation-outcomes.csv")]
    public async Task<IActionResult> ExportFieldValidationCsv(CancellationToken ct)
    {
        var userId = GetUserId();
        var rows = await db.RecommendationFeedbacks.AsNoTracking()
            .Include(f => f.SoilSample)
            .Where(f => f.UserId == userId && f.SoilSample.UserId == userId)
            .OrderByDescending(f => f.RecordedAtUtc)
            .ToListAsync(ct);

        static string CsvSafe(string? raw)
        {
            var s = (raw ?? string.Empty).Replace("\"", "\"\"");
            if (s.Length > 0 && (s[0] == '=' || s[0] == '+' || s[0] == '-' || s[0] == '@' || s[0] == '\t' || s[0] == '\r'))
                s = "'" + s;
            return $"\"{s}\"";
        }

        var sb = new System.Text.StringBuilder();
        sb.AppendLine("SampleCode,Region,RecordedAtUtc,PredictedCrop,ActualCropPlanted,FollowedAI,PredictedYieldTHa,ActualYieldTHa,BaselinePh,PostSeasonPh,BaselineEc,PostSeasonEc,PostSeasonEspPct,AgronomistVerdict,ModelVersion,RuleEngineVersion");
        foreach (var r in rows)
        {
            sb.AppendLine(string.Join(",",
                CsvSafe(r.SoilSample.SampleCode),
                CsvSafe(r.SoilSample.Region),
                CsvSafe(r.RecordedAtUtc.ToString("O")),
                CsvSafe(r.SoilSample.TopRecommendedCrop),
                CsvSafe(r.ActualCropPlanted),
                r.FollowedRecommendation ? "true" : "false",
                r.PredictedYieldTHa?.ToString(CultureInfo.InvariantCulture) ?? "",
                r.ActualHarvestedYieldTHa?.ToString(CultureInfo.InvariantCulture) ?? "",
                r.SoilSample.Ph.ToString(CultureInfo.InvariantCulture),
                r.PostSeasonPh?.ToString(CultureInfo.InvariantCulture) ?? "",
                r.SoilSample.Ec.ToString(CultureInfo.InvariantCulture),
                r.PostSeasonEc?.ToString(CultureInfo.InvariantCulture) ?? "",
                r.PostSeasonEspPct?.ToString(CultureInfo.InvariantCulture) ?? "",
                CsvSafe(r.AgronomistVerdict),
                CsvSafe(r.SoilSample.ModelVersionUsed),
                CsvSafe(r.SoilSample.RuleEngineVersion)));
        }
        return File(System.Text.Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", "TerraMind-Field-Validation-Outcomes.csv");
    }

    /// <summary>
    /// LIMS Batch CSV Dry-Run Validation Preview: detects missing headers, out-of-range chemistry,
    /// duplicate SampleCodes, and extended laboratory columns (SAR, ESP, CEC, Zn, CaCO3) before import.
    /// </summary>
    [HttpPost("batch-csv/preview")]
    [RequestSizeLimit(10_000_000)]
    public async Task<IActionResult> PreviewBatchCsv(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { error = "EmptyFile", message = "Please upload a valid CSV file." });

        using var reader = new StreamReader(file.OpenReadStream());
        var headerLine = await reader.ReadLineAsync(ct);
        if (string.IsNullOrWhiteSpace(headerLine))
            return BadRequest(new { error = "MissingHeader", message = "CSV header row is missing." });

        var headers = headerLine.Split(',').Select(h => h.Trim().ToLowerInvariant()).ToList();
        var required = new[] { "n", "p", "k", "temperature", "humidity", "ph", "rainfall" };
        var missingHeaders = required.Where(r => !headers.Contains(r)).ToList();
        var detectedExtended = new[] { "sar", "esp", "cec", "caco3", "zn", "fe", "b", "sand", "silt", "clay", "ph_method", "p_method", "sample_code" }
            .Where(h => headers.Contains(h)).ToList();

        var userId = GetUserId();
        var existingCodes = new HashSet<string>(
            await db.SoilSamples.AsNoTracking().Where(s => s.UserId == userId).Select(s => s.SampleCode).ToListAsync(ct),
            StringComparer.OrdinalIgnoreCase);
        var seenInBatch = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var rowErrors = new List<object>();
        int totalRows = 0, validRows = 0, duplicateCount = 0;
        int idxPh = headers.IndexOf("ph"), idxEc = headers.IndexOf("ec"), idxCode = headers.IndexOf("sample_code");

        while (!reader.EndOfStream && totalRows < 250)
        {
            var line = await reader.ReadLineAsync(ct);
            if (string.IsNullOrWhiteSpace(line)) continue;
            totalRows++;
            var cols = line.Split(',');
            var errs = new List<string>();

            if (cols.Length < required.Length)
                errs.Add($"Expected at least {required.Length} columns, found {cols.Length}.");

            if (idxPh >= 0 && idxPh < cols.Length && double.TryParse(cols[idxPh], System.Globalization.CultureInfo.InvariantCulture, out var phVal))
            {
                if (phVal < 2.5 || phVal > 11.5) errs.Add($"pH {phVal} outside plausible lab range [2.5, 11.5].");
            }
            else if (idxPh >= 0) errs.Add("Invalid or missing numeric pH.");

            if (idxEc >= 0 && idxEc < cols.Length && !string.IsNullOrWhiteSpace(cols[idxEc]))
            {
                if (!double.TryParse(cols[idxEc], System.Globalization.CultureInfo.InvariantCulture, out var ecVal) || ecVal < 0 || ecVal > 40)
                    errs.Add("EC outside plausible lab range [0, 40] dS/m.");
            }

            if (idxCode >= 0 && idxCode < cols.Length && !string.IsNullOrWhiteSpace(cols[idxCode]))
            {
                var code = cols[idxCode].Trim();
                if (existingCodes.Contains(code) || !seenInBatch.Add(code))
                {
                    duplicateCount++;
                    errs.Add($"Duplicate SampleCode '{code}' detected.");
                }
            }

            if (errs.Count > 0)
                rowErrors.Add(new { rowNumber = totalRows + 1, errors = errs });
            else
                validRows++;
        }

        return Ok(new
        {
            fileName = file.FileName,
            canImport = missingHeaders.Count == 0 && validRows > 0,
            totalRowsScanned = totalRows,
            validRows,
            invalidRows = rowErrors.Count,
            duplicateCodesDetected = duplicateCount,
            missingRequiredHeaders = missingHeaders,
            detectedExtendedLabColumns = detectedExtended,
            rowErrors = rowErrors.Take(30)
        });
    }
}