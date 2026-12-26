using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using TerraMind.Server.Application.DTOs;
using TerraMind.Server.Controllers;
using TerraMind.Server.Domain.Entities;
using TerraMind.Server.Infrastructure.AI;
using TerraMind.Server.Infrastructure.Observability;
using TerraMind.Server.Infrastructure.Persistence;
using TerraMind.Server.Infrastructure.Reporting;
using TerraMind.Server.Infrastructure.Security;

namespace TerraMind.Tests;

[TestFixture]
public sealed class ControllersAndPersistenceTests
{
    private sealed class FakeHttpClientFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new();
    }

    private sealed class FakePythonAiClient : IPythonAiClient
    {
        public Task<AiPredictionResponse> PredictAsync(AnalyzeSoilRequest sample, CancellationToken ct = default) =>
            Task.FromResult(PythonAiClient.BuildFallbackPrediction(sample));

        public Task<AiAdvisoryEnvelope> GenerateAdvisoryAsync(
            AnalyzeSoilRequest sample,
            string? question,
            string language = "en",
            string currency = "PKR",
            CancellationToken ct = default,
            string? targetCrop = null)
        {
            var pred = PythonAiClient.BuildFallbackPrediction(sample);
            return Task.FromResult(new AiAdvisoryEnvelope
            {
                Prediction = pred,
                Advisory = new AiAdvisoryPayload
                {
                    Language = language,
                    EngineMode = "google_gemini_mcp_live",
                    ModelUsed = "gemini-4-hydrogen",
                    AdvisoryMarkdown = language == "ur"
                        ? $"## زرعی رپورٹ {pred.TopCrops[0].Crop}\nیوریا اور ڈی اے پی تجویز کردہ۔ {question}"
                        : $"## Verified Advisory for {pred.TopCrops[0].Crop}\nApply split Urea and monitor EC ({sample.Ec} dS/m). {question}",
                    VoiceSummaryText = "Verified voice summary",
                    FertilizerPrescription = new { urea_46_0_0 = 110.5, dap_18_46_0 = 45.0, mop_0_0_60 = 20.0 },
                    SalinityAssessment = new { risk_level = sample.Ec >= 3.8 ? "Critical" : "Low" },
                    EconomicRoi = new { currency, most_profitable_crop = pred.TopCrops[0].Crop, crops = Array.Empty<object>() },
                    McpToolTrace = new[] { new { tool = "calculate_fertilizer_prescription", status = "ok" } }
                }
            });
        }

        public Task<JsonElement> GetGeoClimateAsync(double latitude, double longitude, CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse("""{"mode":"live_nasa_open_meteo","temperature":26.4,"humidity":68.0,"rainfall":140.0,"soil_moisture_m3_m3":0.26,"suggested_season":"Kharif"}""").RootElement.Clone());

        public Task<JsonElement> AnalyzeVisionAsync(Stream imageStream, string fileName, string contentType, string sampleType, double nitrogen, double ph, double ec, double organicCarbon, string language, CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse("""{"engine_mode":"free_spectral_cv_fusion","visual_severity":"High","findings_en":["Chlorosis detected"],"findings_ur":["زردی کی نشاندہی"]}""").RootElement.Clone());

        public Task<JsonElement> EvaluateDriftAsync(IEnumerable<object> samples, CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse("""{"status":"healthy","overall_psi":0.03,"drift_alert":false,"features":[]}""").RootElement.Clone());

        public Task<JsonElement> GetBenchmarksAsync(CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse("""{"selected_production_models":{"crop_model":"Random Forest","fertility_model":"XGBoost"}}""").RootElement.Clone());

        public Task<JsonElement> GetGovernanceAsync(CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse("""{"rule_engine_version":"TM-AGRO-2.0.0"}""").RootElement.Clone());

        public Task<JsonElement> GetMcpToolsAsync(CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse("""{"server_name":"TerraMind-Agronomy-MCP","tools":[{"name":"calculate_fertilizer_prescription"}]}""").RootElement.Clone());

        public Task<JsonElement> GetHealthAsync(CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse("""{"status":"healthy","models_loaded":true}""").RootElement.Clone());
    }

    private static (TerraMindDbContext Db, IConfiguration Config, IJwtTokenService Jwt, IPasswordHashingService Hasher, IAtRestEncryptionService Enc) CreateTestContext()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "https://terramind.test",
                ["Jwt:Audience"] = "https://terramind.test/api",
                ["Jwt:SigningKey"] = "TerraMind-Enterprise-Test-HMAC-SHA512-Key-More-Than-64-Chars-2026!!!!",
                ["Security:EncryptionKey"] = "TerraMind-Test-AES256-GCM-Key-2026!!"
            })
            .Build();

        var enc = new AesGcmEncryptionService(config);
        var options = new DbContextOptionsBuilder<TerraMindDbContext>()
            .UseInMemoryDatabase($"TerraMindTest_{Guid.NewGuid():N}")
            .Options;

        var db = new TerraMindDbContext(options, enc);
        return (db, config, new JwtTokenService(config), new PasswordHashingService(), enc);
    }

    private static void AttachUser(ControllerBase controller, Guid userId, string email, string role = "Agronomist")
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim("sub", userId.ToString()),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Role, role)
        };
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer"))
            }
        };
    }

    [Test]
    public async Task AuthFlow_RegisterLoginRefreshRotationReuseRevocationAndLockout()
    {
        var (db, config, jwt, hasher, _) = CreateTestContext();
        await using var _db = db;

        var totp = new TotpTwoFactorService();
        var auth = new AuthController(db, hasher, jwt, totp, config)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        // 1. Weak password rejected (400)
        var weakResult = await auth.Register(new RegisterRequest
        {
            FullName = "Weak User",
            Email = "weak@terramind.ai",
            Password = "password123"
        }, CancellationToken.None);
        Assert.That(weakResult.Result, Is.TypeOf<BadRequestObjectResult>());

        // 2. Strong registration succeeds (201) + XSS sanitized in name
        var regResult = await auth.Register(new RegisterRequest
        {
            FullName = "<script>alert(1)</script>Dr. Hadia Imran",
            Email = "hadia@terramind.ai",
            Password = "StrongPassword@2026!",
            Organization = "Soil Lab",
            ContactPhone = "+92-300-9998887"
        }, CancellationToken.None);

        var created = regResult.Result as CreatedAtActionResult;
        Assert.That(created, Is.Not.Null);
        var authResp = created!.Value as AuthResponse;
        Assert.That(authResp, Is.Not.Null);
        Assert.That(authResp!.User.FullName, Is.EqualTo("Dr. Hadia Imran"));
        Assert.That(authResp.AccessToken, Is.Not.Empty);
        Assert.That(authResp.RefreshToken, Is.Not.Empty);

        // 3. Duplicate email rejected (409)
        var dupResult = await auth.Register(new RegisterRequest
        {
            FullName = "Duplicate",
            Email = "hadia@terramind.ai",
            Password = "StrongPassword@2026!"
        }, CancellationToken.None);
        Assert.That(dupResult.Result, Is.TypeOf<ConflictObjectResult>());

        // 4. Refresh token rotation succeeds
        var firstRefresh = authResp.RefreshToken;
        var rotatedResult = await auth.Refresh(new RefreshRequest { RefreshToken = firstRefresh }, CancellationToken.None);
        var rotatedOk = rotatedResult.Result as OkObjectResult;
        Assert.That(rotatedOk, Is.Not.Null);
        var rotatedAuth = (AuthResponse)rotatedOk!.Value!;
        Assert.That(rotatedAuth.RefreshToken, Is.Not.EqualTo(firstRefresh));

        // 5. Counter-verify REUSE ATTACK: replaying old revoked refresh token must revoke ENTIRE family!
        var replayResult = await auth.Refresh(new RefreshRequest { RefreshToken = firstRefresh }, CancellationToken.None);
        Assert.That(replayResult.Result, Is.TypeOf<UnauthorizedObjectResult>());

        // Now even the legitimate rotated refresh token must be revoked!
        var followUpWithNewToken = await auth.Refresh(new RefreshRequest { RefreshToken = rotatedAuth.RefreshToken }, CancellationToken.None);
        Assert.That(followUpWithNewToken.Result, Is.TypeOf<UnauthorizedObjectResult>());

        var criticalAuditExists = await db.AuditLogs.AnyAsync(l => l.EventType == "REFRESH_TOKEN_REUSE_ATTACK" && l.Severity == "Critical");
        Assert.That(criticalAuditExists, Is.True);

        // 6. Brute-force account lockout after 5 failed attempts -> 423 Locked
        for (int i = 0; i < 5; i++)
        {
            var badLogin = await auth.Login(new LoginRequest { Email = "hadia@terramind.ai", Password = "Wrong@Password99" }, CancellationToken.None);
            Assert.That(badLogin.Result, Is.TypeOf<UnauthorizedObjectResult>());
        }
        var lockedLogin = await auth.Login(new LoginRequest { Email = "hadia@terramind.ai", Password = "StrongPassword@2026!" }, CancellationToken.None);
        var lockedObj = lockedLogin.Result as ObjectResult;
        Assert.That(lockedObj?.StatusCode, Is.EqualTo(StatusCodes.Status423Locked));
    }

    [Test]
    public async Task SoilAnalysis_PgVectorSimilarity_BatchCsv_Advisory_And_QuestPdfReport()
    {
        var (db, _, _, hasher, _) = CreateTestContext();
        await using var _db = db;

        // Seed reference profiles with 128D embeddings
        await DbSeeder.SeedAsync(db, hasher, NullLogger.Instance);
        var demoUser = await db.Users.FirstAsync();

        var aiClient = new FakePythonAiClient();
        var pdfService = new SoilReportPdfService();
        var controller = new SoilSamplesController(db, aiClient, pdfService);
        AttachUser(controller, demoUser.Id, demoUser.Email, demoUser.Role);

        // 1. Analyze a new soil sample with sensitive notes + XSS attempt
        var analyzeRes = await controller.AnalyzeSoil(new AnalyzeSoilRequest
        {
            Region = "Faisalabad Agronomy Plot",
            Nitrogen = 90,
            Phosphorus = 47,
            Potassium = 43,
            Temperature = 24.0,
            Humidity = 82.0,
            Ph = 6.6,
            Rainfall = 230.0,
            Ec = 1.0,
            OrganicCarbon = 0.92,
            SoilTexture = "Clay",
            Season = "Kharif",
            FieldNotes = "<script>bad()</script>Canal plot verified by PhD lab team.",
            PlotIdentifier = "FSD-09-ALPHA",
            GenerateAiAdvisory = true
        }, CancellationToken.None);

        var created = analyzeRes as CreatedAtActionResult;
        Assert.That(created, Is.Not.Null);

        var persistedSample = await db.SoilSamples
            .Include(s => s.AdvisoryReports)
            .OrderByDescending(s => s.CreatedAtUtc)
            .FirstAsync(s => s.Region == "Faisalabad Agronomy Plot");

        Assert.That(persistedSample.FertilityClass, Is.EqualTo("Optimal"));
        Assert.That(persistedSample.EncryptedFieldNotes, Is.EqualTo("Canal plot verified by PhD lab team."));
        Assert.That(persistedSample.EmbeddingVectorLiteral, Does.StartWith("["));
        Assert.That(persistedSample.AdvisoryReports.Count, Is.EqualTo(1));

        // 2. pgvector Semantic Soil Twin Search: should match the seeded Punjab Indus Basin paddy plot as #1!
        var simRes = await controller.FindSimilarSoilProfiles(persistedSample.Id, topK: 3, CancellationToken.None) as OkObjectResult;
        Assert.That(simRes, Is.Not.Null);
        var simJson = JsonSerializer.Serialize(simRes!.Value);
        using var simDoc = JsonDocument.Parse(simJson);
        var matches = simDoc.RootElement.GetProperty("matches");
        Assert.That(matches.GetArrayLength(), Is.EqualTo(3));
        var topMatch = matches[0];
        Assert.That(topMatch.GetProperty("SampleCode").GetString(), Is.EqualTo("TM-LAB-1001"));
        Assert.That(topMatch.GetProperty("Similarity").GetDouble(), Is.GreaterThan(0.95));

        // 3. QuestPDF Executive Soil Report generation -> valid %PDF- binary stream
        var pdfRes = await controller.DownloadPdfReport(persistedSample.Id, CancellationToken.None) as FileContentResult;
        Assert.That(pdfRes, Is.Not.Null);
        Assert.That(pdfRes!.ContentType, Is.EqualTo("application/pdf"));
        Assert.That(pdfRes.FileContents.Length, Is.GreaterThan(4000));
        var headerStr = Encoding.ASCII.GetString(pdfRes.FileContents, 0, 5);
        Assert.That(headerStr, Is.EqualTo("%PDF-"));

        // 4. Batch CSV Upload
        var csvContent = "N,P,K,temperature,humidity,ph,rainfall,ec,organic_carbon,soil_texture,season,region\n" +
                         "88,44,41,24.2,80,6.5,215,1.1,0.9,Clay,Kharif,BatchPlot1\n" +
                         "42,20,25,31.5,52,8.8,55,5.1,0.3,Clay,Kharif,BatchPlot2\n";
        await using var csvStream = new MemoryStream(Encoding.UTF8.GetBytes(csvContent));
        var formFile = new FormFile(csvStream, 0, csvStream.Length, "file", "lab_batch.csv");

        var batchRes = await controller.BatchUploadCsv(formFile, CancellationToken.None) as OkObjectResult;
        Assert.That(batchRes, Is.Not.Null);
        var batchJson = JsonSerializer.Serialize(batchRes!.Value);
        Assert.That(batchJson, Does.Contain("\"processedCount\":2"));

        // 5. Gemini + MCP Follow-Up Advisory Controller
        var advisoryController = new AdvisoryController(db, aiClient);
        AttachUser(advisoryController, demoUser.Id, demoUser.Email, demoUser.Role);
        var advRes = await advisoryController.Generate(new GenerateAdvisoryRequest
        {
            SoilSampleId = persistedSample.Id,
            Question = "Best split timing for urea?"
        }, CancellationToken.None) as OkObjectResult;
        Assert.That(advRes, Is.Not.Null);
        Assert.That(JsonSerializer.Serialize(advRes!.Value), Does.Contain("gemini-4-hydrogen"));

        // 6. Security Audit Posture Controller
        var secController = new SecurityAuditController(db);
        AttachUser(secController, demoUser.Id, demoUser.Email, demoUser.Role);
        var secRes = await secController.GetSecurityPosture(CancellationToken.None) as OkObjectResult;
        Assert.That(secRes, Is.Not.Null);
        Assert.That(JsonSerializer.Serialize(secRes!.Value), Does.Contain("AES-256-GCM"));

        // 7. Geo (Free NASA POWER + Open-Meteo), Multimodal Vision Fusion & PSI Drift Controllers
        var geoVision = new GeoAndVisionController(aiClient, new FakeHttpClientFactory());
        AttachUser(geoVision, demoUser.Id, demoUser.Email, demoUser.Role);
        var geoRes = await geoVision.LookupClimate(new GeoClimateQueryRequest { Latitude = 31.5204, Longitude = 74.3587 }, CancellationToken.None) as OkObjectResult;
        Assert.That(geoRes, Is.Not.Null);
        Assert.That(JsonSerializer.Serialize(geoRes!.Value), Does.Contain("live_nasa_open_meteo"));

        // Reject unsupported file type on Vision endpoint
        await using var badStream = new MemoryStream("not-an-image"u8.ToArray());
        var badImg = new FormFile(badStream, 0, badStream.Length, "file", "malware.exe");
        var badVisRes = await geoVision.AnalyzeVision(badImg, ct: CancellationToken.None);
        Assert.That(badVisRes, Is.TypeOf<BadRequestObjectResult>());

        // Valid JPEG upload succeeds
        await using var jpgStream = new MemoryStream(new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 });
        var okImg = new FormFile(jpgStream, 0, jpgStream.Length, "file", "leaf.jpg") { Headers = new HeaderDictionary(), ContentType = "image/jpeg" };
        var okVisRes = await geoVision.AnalyzeVision(okImg, "leaf", 45, 8.5, 2.0, 0.4, "ur", CancellationToken.None) as OkObjectResult;
        Assert.That(okVisRes, Is.Not.Null);
        Assert.That(JsonSerializer.Serialize(okVisRes!.Value), Does.Contain("free_spectral_cv_fusion"));

        // PSI Drift Endpoint
        var modelsCtrl = new ModelsController(aiClient, db);
        AttachUser(modelsCtrl, demoUser.Id, demoUser.Email, demoUser.Role);
        var driftRes = await modelsCtrl.GetDataDrift(CancellationToken.None) as OkObjectResult;
        Assert.That(driftRes, Is.Not.Null);
        Assert.That(JsonSerializer.Serialize(driftRes!.Value), Does.Contain("overall_psi"));

        // 8. Phase 5 Empirical Field-Outcome & Calibration Metrics (MAE, RMSE, Brier, ECE, ΔEC, CSV-injection-safe export)
        var fbRes = await controller.RecordOutcomeFeedback(persistedSample.Id, new RecordOutcomeFeedbackRequest
        {
            FollowedRecommendation = true,
            ActualCropPlanted = persistedSample.TopRecommendedCrop,
            PredictedYieldTHa = 5.0,
            ActualHarvestedYieldTHa = 4.6,
            PostSeasonPh = 6.7,
            PostSeasonEc = 0.8,
            PostSeasonEspPct = 2.5,
            AgronomistVerdict = "Agreed",
            OutcomeNotes = "=cmd|' /C calc'!A0 Harvest verified by lab."
        }, CancellationToken.None) as CreatedResult;
        Assert.That(fbRes, Is.Not.Null);

        var metricsRes = await controller.GetFieldValidationMetrics(CancellationToken.None) as OkObjectResult;
        Assert.That(metricsRes, Is.Not.Null);
        using var mDoc = JsonDocument.Parse(JsonSerializer.Serialize(metricsRes!.Value));
        Assert.That(mDoc.RootElement.GetProperty("totalOutcomesLogged").GetInt32(), Is.EqualTo(1));
        Assert.That(mDoc.RootElement.GetProperty("yieldMaeTHa").GetDouble(), Is.EqualTo(0.4).Within(0.01));
        Assert.That(mDoc.RootElement.GetProperty("yieldRmseTHa").GetDouble(), Is.EqualTo(0.4).Within(0.01));
        Assert.That(mDoc.RootElement.GetProperty("top1CropMatchRatePct").GetDouble(), Is.EqualTo(100.0));
        Assert.That(mDoc.RootElement.GetProperty("agronomistAgreementRatePct").GetDouble(), Is.EqualTo(100.0));
        Assert.That(mDoc.RootElement.GetProperty("brierScore").GetDouble(), Is.LessThan(0.15));
        Assert.That(mDoc.RootElement.GetProperty("meanPostSeasonEcDeltaDsM").GetDouble(), Is.EqualTo(-0.2).Within(0.01));

        var csvRes = await controller.ExportFieldValidationCsv(CancellationToken.None) as FileContentResult;
        Assert.That(csvRes, Is.Not.Null);
        var csvText = Encoding.UTF8.GetString(csvRes!.FileContents);
        Assert.That(csvText, Does.Contain("SampleCode,Region,RecordedAtUtc"));
        Assert.That(csvText, Does.Contain("Agreed"));
    }

    [Test]
    public async Task TwoFactorAuth_SetupEnableEnforceOnLoginAndDisable()
    {
        var (db, config, jwt, hasher, _) = CreateTestContext();
        await using var _db = db;
        var totp = new TotpTwoFactorService();
        var auth = new AuthController(db, hasher, jwt, totp, config)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        var reg = (await auth.Register(new RegisterRequest
        {
            FullName = "2FA Test Agronomist",
            Email = "2fa@terramind.ai",
            Password = "StrongPassword@2026!"
        }, CancellationToken.None)).Result as CreatedAtActionResult;
        var user = ((AuthResponse)reg!.Value!).User;

        AttachUser(auth, user.Id, user.Email, user.Role);
        var setupRes = await auth.SetupTwoFactor(false, CancellationToken.None) as OkObjectResult;
        Assert.That(setupRes, Is.Not.Null);
        var secret = JsonDocument.Parse(JsonSerializer.Serialize(setupRes!.Value)).RootElement.GetProperty("secret").GetString()!;

        var validCode = totp.ComputeCode(secret);
        var enableRes = await auth.EnableTwoFactor(new TotpCodeRequest { Code = validCode }, CancellationToken.None) as OkObjectResult;
        Assert.That(enableRes, Is.Not.Null);

        // Counter-verify: Login without TOTP code is blocked with 403 TwoFactorRequired
        var loginNoCode = (await auth.Login(new LoginRequest { Email = "2fa@terramind.ai", Password = "StrongPassword@2026!" }, CancellationToken.None)).Result as ObjectResult;
        Assert.That(loginNoCode?.StatusCode, Is.EqualTo(StatusCodes.Status403Forbidden));

        // Login with valid TOTP code succeeds (200 OK)
        var loginWithCode = (await auth.Login(new LoginRequest { Email = "2fa@terramind.ai", Password = "StrongPassword@2026!", TotpCode = totp.ComputeCode(secret) }, CancellationToken.None)).Result as OkObjectResult;
        Assert.That(loginWithCode, Is.Not.Null);

        // Disable 2FA cleanly
        var disableRes = await auth.DisableTwoFactor(new TotpCodeRequest { Code = totp.ComputeCode(secret) }, CancellationToken.None) as OkObjectResult;
        Assert.That(disableRes, Is.Not.Null);
    }

    [Test]
    public async Task V33_GovernanceRegistry_And_ProductionTelemetrySnapshot_ExposeExactVersionsAndMetrics()
    {
        var (db, config, _, _, _) = CreateTestContext();
        await using var _db = db;
        var aiClient = new PythonAiClient(
            new HttpClient { BaseAddress = new Uri("http://127.0.0.1:1") },
            config,
            NullLogger<PythonAiClient>.Instance);

        var gov = await aiClient.GetGovernanceAsync(CancellationToken.None);
        Assert.That(gov.GetProperty("governance_version").GetString(), Is.EqualTo("TM-GOV-3.3.0"));
        Assert.That(gov.GetProperty("rule_engine_version").GetString(), Is.EqualTo(ScientificAgronomyEngine.RuleEngineVersion));
        Assert.That(gov.GetProperty("crop_kb_version").GetString(), Is.EqualTo(EcoCropSqiEngine.CropKbVersion));
        Assert.That(gov.GetProperty("crop_count").GetInt32(), Is.EqualTo(45));
        Assert.That(gov.TryGetProperty("threshold_governance", out var tg) && tg.ValueKind == JsonValueKind.Object, Is.True);
        Assert.That(tg.GetProperty("regional_calibration_profiles").GetArrayLength(), Is.GreaterThanOrEqualTo(6));

        var metrics = new TelemetryMetricsStore();
        metrics.Record(200, 12.5);
        metrics.Record(200, 20.0);
        metrics.Record(500, 40.0);
        metrics.RecordAiInference(usedFallback: false);
        metrics.RecordAiInference(usedFallback: true);
        metrics.RecordUnusualLabInput();
        metrics.RecordDbQuery(4.2);
        var snap = JsonSerializer.SerializeToElement(metrics.GetSnapshot());
        Assert.That(snap.GetProperty("requests_total").GetInt64(), Is.EqualTo(3));
        Assert.That(snap.GetProperty("errors_4xx_5xx_total").GetInt64(), Is.EqualTo(1));
        Assert.That(snap.GetProperty("errors_5xx_total").GetInt64(), Is.EqualTo(1));
        Assert.That(snap.GetProperty("p50_latency_ms").GetDouble(), Is.EqualTo(20.0).Within(0.1));
        Assert.That(snap.GetProperty("p95_latency_ms").GetDouble(), Is.EqualTo(40.0).Within(0.1));
        Assert.That(snap.GetProperty("p99_latency_ms").GetDouble(), Is.EqualTo(40.0).Within(0.1));
        Assert.That(snap.GetProperty("ai_fallback_rate_pct").GetDouble(), Is.EqualTo(50.0));
        Assert.That(snap.GetProperty("unusual_lab_inputs_total").GetInt64(), Is.EqualTo(1));
        Assert.That(snap.GetProperty("db_queries_tracked").GetInt64(), Is.EqualTo(1));
        Assert.That(metrics.RenderPrometheusText(), Does.Contain("terramind_server_errors_5xx_total 1"));
        Assert.That(metrics.RenderPrometheusText(), Does.Contain("quantile=\"0.95\""));

        // V4 Phase 4 & 5: Offline verification of 10-year NASA Seasonal GDD + ISRIC SoilGrids 2.0 parser (strictly separate from lab)
        double[] tMean = [12, 15, 21, 27, 33, 36, 34, 33, 31, 26, 19, 14];
        double[] tMax  = [19, 22, 28, 35, 41, 43, 39, 38, 37, 33, 27, 21];
        double[] tMin  = [ 5,  8, 14, 19, 25, 29, 29, 28, 25, 19, 11,  7];
        double[] pDay  = [0.4, 0.5, 0.8, 0.5, 0.4, 1.1, 3.8, 3.5, 1.5, 0.2, 0.1, 0.2];
        var clim = JsonSerializer.SerializeToElement(PythonAiClient.ComputeSeasonalClimatologySummary(tMean, tMax, tMin, pDay));
        Assert.That(clim.GetProperty("rabi_nov_apr").GetProperty("gdd_base5_c_days").GetDouble(), Is.GreaterThan(2000));
        Assert.That(clim.GetProperty("kharif_may_oct").GetProperty("gdd_base10_c_days").GetDouble(), Is.GreaterThan(3500));
        Assert.That(clim.GetProperty("peak_monthly_tmax_c").GetDouble(), Is.EqualTo(43.0));

        const string sampleSgJson = """
        {"properties":{"layers":[
          {"name":"phh2o","depths":[{"label":"0-5cm","values":{"mean":78}},{"label":"5-15cm","values":{"mean":81}}]},
          {"name":"soc","depths":[{"label":"0-5cm","values":{"mean":75}},{"label":"5-15cm","values":{"mean":60}}]},
          {"name":"cec","depths":[{"label":"0-5cm","values":{"mean":160}},{"label":"5-15cm","values":{"mean":160}}]},
          {"name":"clay","depths":[{"label":"0-5cm","values":{"mean":240}},{"label":"5-15cm","values":{"mean":270}}]}
        ]}}
        """;
        var sg = JsonSerializer.SerializeToElement(PythonAiClient.ParseSoilGridsEstimate(sampleSgJson, 184.0)!);
        Assert.That(sg.GetProperty("observation_type").GetString(), Is.EqualTo("MODELLED_GEOSPATIAL_ESTIMATE"));
        Assert.That(sg.GetProperty("overwrites_measured_lab").GetBoolean(), Is.False);
        Assert.That(sg.GetProperty("estimated_ph_h2o").GetDouble(), Is.EqualTo(8.0).Within(0.05));
        Assert.That(sg.GetProperty("estimated_organic_carbon_pct").GetDouble(), Is.EqualTo(0.65).Within(0.02));
        Assert.That(sg.GetProperty("estimated_cec_cmol_kg").GetDouble(), Is.EqualTo(16.0).Within(0.1));
        Assert.That(sg.GetProperty("elevation_m").GetDouble(), Is.EqualTo(184.0));
    }

    [Test]
    public async Task V4_ReproducibleAuditBundle_ContainsTamperEvidentSha256AndProvenance()
    {
        var (db, config, _, hasher, _) = CreateTestContext();
        await using var _db = db;
        await DbSeeder.SeedAsync(db, hasher, NullLogger.Instance);
        var user = await db.Users.FirstAsync();

        var aiClient = new PythonAiClient(new HttpClient { BaseAddress = new Uri("http://127.0.0.1:1") }, config, NullLogger<PythonAiClient>.Instance);
        var metrics = new TelemetryMetricsStore();
        var ctrl = new SoilSamplesController(db, aiClient, new SoilReportPdfService(), metrics)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        AttachUser(ctrl, user.Id, user.Email, user.Role);

        var created = await ctrl.AnalyzeSoil(new AnalyzeSoilRequest
        {
            Region = "Faisalabad, Punjab, Pakistan",
            Nitrogen = 95, Phosphorus = 32, Potassium = 140,
            Ph = 7.8, Ec = 1.2, OrganicCarbon = 0.75,
            Temperature = 20, Humidity = 55, Rainfall = 35,
            SoilTexture = "Loamy", Season = "Rabi", GenerateAiAdvisory = true
        }, CancellationToken.None) as CreatedAtActionResult;
        Assert.That(created, Is.Not.Null);
        var sampleId = JsonDocument.Parse(JsonSerializer.Serialize(created!.Value)).RootElement.GetProperty("Id").GetGuid();

        var auditRes = await ctrl.ExportReproducibleAuditBundle(sampleId, CancellationToken.None) as OkObjectResult;
        Assert.That(auditRes, Is.Not.Null);
        using var doc = JsonDocument.Parse(JsonSerializer.Serialize(auditRes!.Value));
        var sha = doc.RootElement.GetProperty("bundle_integrity_sha256").GetString();
        Assert.That(sha, Is.Not.Null.And.Length.EqualTo(64));
        var rec = doc.RootElement.GetProperty("record");
        Assert.That(rec.GetProperty("audit_schema_version").GetString(), Is.EqualTo("TM-AUDIT-BUNDLE-4.0.0"));
        Assert.That(rec.GetProperty("provenance").GetProperty("crop_kb_version").GetString(), Is.EqualTo(EcoCropSqiEngine.CropKbVersion));
        Assert.That(rec.GetProperty("measured_laboratory_inputs").GetProperty("ph").GetDouble(), Is.EqualTo(7.8));
        Assert.That(rec.GetProperty("shap_explanations").GetProperty("crop_attributions").GetArrayLength(), Is.GreaterThan(0));
    }

    [Test]
    public async Task V4_BoundedMemoryCache_EnforcesStrictTenantIsolation_InstantWriteInvalidation_AndTelemetry()
    {
        var (db, config, _, hasher, _) = CreateTestContext();
        await using var _db = db;
        await DbSeeder.SeedAsync(db, hasher, NullLogger.Instance);
        var userA = await db.Users.FirstAsync();
        var userB = new ApplicationUser
        {
            FullName = "Tenant B Agronomist",
            Email = "tenantb@terramind.ai",
            NormalizedEmail = "TENANTB@TERRAMIND.AI",
            PasswordHash = hasher.HashPassword("StrongPass@2026!"),
            Role = "Agronomist"
        };
        db.Users.Add(userB);
        await db.SaveChangesAsync();

        using var memCache = new MemoryCache(new MemoryCacheOptions { SizeLimit = 2048, CompactionPercentage = 0.25 });
        var versions = new UserCacheVersionStore();
        var metrics = new TelemetryMetricsStore();
        var aiClient = new PythonAiClient(
            new HttpClient { BaseAddress = new Uri("http://127.0.0.1:1") },
            config,
            NullLogger<PythonAiClient>.Instance,
            metrics,
            memCache);

        var ctrlA = new SoilSamplesController(db, aiClient, new SoilReportPdfService(), metrics, memCache, versions)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        AttachUser(ctrlA, userA.Id, userA.Email, userA.Role);

        var ctrlB = new SoilSamplesController(db, aiClient, new SoilReportPdfService(), metrics, memCache, versions)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };
        AttachUser(ctrlB, userB.Id, userB.Email, userB.Role);

        // 1. User A: first List() is a cache MISS, second List() is an instant cache HIT
        var listA1 = await ctrlA.List(page: 1, pageSize: 20, ct: CancellationToken.None) as OkObjectResult;
        Assert.That(listA1, Is.Not.Null);
        var countA1 = JsonDocument.Parse(JsonSerializer.Serialize(listA1!.Value)).RootElement.GetProperty("total").GetInt32();
        Assert.That(countA1, Is.GreaterThan(0));

        var listA2 = await ctrlA.List(page: 1, pageSize: 20, ct: CancellationToken.None) as OkObjectResult;
        Assert.That(listA2, Is.Not.Null);
        Assert.That(JsonDocument.Parse(JsonSerializer.Serialize(listA2!.Value)).RootElement.GetProperty("total").GetInt32(), Is.EqualTo(countA1));

        // 2. Strict Tenant Isolation: User B must NEVER see User A's cached list
        var listB1 = await ctrlB.List(page: 1, pageSize: 20, ct: CancellationToken.None) as OkObjectResult;
        Assert.That(listB1, Is.Not.Null);
        Assert.That(JsonDocument.Parse(JsonSerializer.Serialize(listB1!.Value)).RootElement.GetProperty("total").GetInt32(), Is.EqualTo(0));

        // 3. Instant Write Invalidation (O(1) version bump): User A creates a sample -> immediate List() sees countA1 + 1
        var vBefore = versions.GetVersion(userA.Id);
        var created = await ctrlA.AnalyzeSoil(new AnalyzeSoilRequest
        {
            Region = "Multan, Punjab, Pakistan",
            Nitrogen = 75, Phosphorus = 28, Potassium = 135,
            Ph = 8.0, Ec = 1.4, OrganicCarbon = 0.65,
            Temperature = 30, Humidity = 48, Rainfall = 55,
            SoilTexture = "Loamy", Season = "Kharif", GenerateAiAdvisory = false
        }, CancellationToken.None) as CreatedAtActionResult;
        Assert.That(created, Is.Not.Null);
        Assert.That(versions.GetVersion(userA.Id), Is.EqualTo(vBefore + 1));

        var newSampleId = JsonDocument.Parse(JsonSerializer.Serialize(created!.Value)).RootElement.GetProperty("Id").GetGuid();
        var listA3 = await ctrlA.List(page: 1, pageSize: 20, ct: CancellationToken.None) as OkObjectResult;
        Assert.That(JsonDocument.Parse(JsonSerializer.Serialize(listA3!.Value)).RootElement.GetProperty("total").GetInt32(), Is.EqualTo(countA1 + 1));

        // 4. GetById caches cleanly for User A, denies User B, and invalidates immediately on Delete
        var getA1 = await ctrlA.GetById(newSampleId, CancellationToken.None) as OkObjectResult;
        var getA2 = await ctrlA.GetById(newSampleId, CancellationToken.None) as OkObjectResult;
        Assert.That(getA1, Is.Not.Null);
        Assert.That(getA2, Is.Not.Null);
        var getB = await ctrlB.GetById(newSampleId, CancellationToken.None);
        Assert.That(getB, Is.TypeOf<NotFoundObjectResult>());

        var delRes = await ctrlA.Delete(newSampleId, CancellationToken.None);
        Assert.That(delRes, Is.TypeOf<NoContentResult>());
        var getAfterDel = await ctrlA.GetById(newSampleId, CancellationToken.None);
        Assert.That(getAfterDel, Is.TypeOf<NotFoundObjectResult>());

        // 5. Governance endpoint caches cleanly within SizeLimit and records cache telemetry
        var gov1 = await aiClient.GetGovernanceAsync(CancellationToken.None);
        var gov2 = await aiClient.GetGovernanceAsync(CancellationToken.None);
        Assert.That(gov1.GetProperty("governance_version").GetString(), Is.EqualTo("TM-GOV-3.3.0"));
        Assert.That(gov2.GetProperty("governance_version").GetString(), Is.EqualTo("TM-GOV-3.3.0"));

        var snap = JsonSerializer.SerializeToElement(metrics.GetSnapshot());
        Assert.That(snap.GetProperty("cache_hits_total").GetInt64(), Is.GreaterThanOrEqualTo(3));
        Assert.That(snap.GetProperty("cache_misses_total").GetInt64(), Is.GreaterThanOrEqualTo(4));
        Assert.That(snap.GetProperty("cache_hit_rate_pct").GetDouble(), Is.GreaterThan(0.0));
        Assert.That(metrics.RenderPrometheusText(), Does.Contain("terramind_memory_cache_hits_total"));
    }
}
