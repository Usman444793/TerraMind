using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using TerraMind.Server.Application.DTOs;
using TerraMind.Server.Controllers;
using TerraMind.Server.Domain.Entities;
using TerraMind.Server.Infrastructure.AI;
using TerraMind.Server.Infrastructure.Persistence;
using TerraMind.Server.Infrastructure.Reporting;
using TerraMind.Server.Infrastructure.Security;

namespace TerraMind.Tests;

[TestFixture]
public sealed class IsolationAndMfaTests
{
    private sealed class StubAiClient : IPythonAiClient
    {
        public Task<AiPredictionResponse> PredictAsync(AnalyzeSoilRequest sample, CancellationToken ct = default) =>
            Task.FromResult(PythonAiClient.BuildFallbackPrediction(sample));

        public Task<AiAdvisoryEnvelope> GenerateAdvisoryAsync(AnalyzeSoilRequest sample, string? question, string language = "en", string currency = "PKR", CancellationToken ct = default, string? targetCrop = null) =>
            Task.FromResult(new AiAdvisoryEnvelope
            {
                Prediction = PythonAiClient.BuildFallbackPrediction(sample),
                Advisory = new AiAdvisoryPayload { Language = language, AdvisoryMarkdown = "Test advisory", ModelUsed = "test" }
            });

        public Task<JsonElement> GetGeoClimateAsync(double latitude, double longitude, CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse("{}").RootElement.Clone());

        public Task<JsonElement> AnalyzeVisionAsync(Stream imageStream, string fileName, string contentType, string sampleType, double nitrogen, double ph, double ec, double organicCarbon, string language, CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse("{}").RootElement.Clone());

        public Task<JsonElement> EvaluateDriftAsync(IEnumerable<object> samples, CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse($$"""{"sample_count":{{samples.Count()}}}""").RootElement.Clone());

        public Task<JsonElement> GetBenchmarksAsync(CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse("{}").RootElement.Clone());

        public Task<JsonElement> GetGovernanceAsync(CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse("{}").RootElement.Clone());

        public Task<JsonElement> GetMcpToolsAsync(CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse("{}").RootElement.Clone());

        public Task<JsonElement> GetHealthAsync(CancellationToken ct = default) =>
            Task.FromResult(JsonDocument.Parse("""{"status":"healthy"}""").RootElement.Clone());
    }

    private static void AttachUser(ControllerBase controller, Guid userId, string email, string role)
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
            new Claim(ClaimTypes.Email, email),
            new Claim(ClaimTypes.Role, role)
        };
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity(claims, "Bearer")) }
        };
    }

    [Test]
    public void TotpTwoFactorService_MatchesOfficialRfc6238Vectors_AndHandlesDriftWindow()
    {
        var totp = new TotpTwoFactorService();
        // Official RFC 6238 SHA-1 test secret ("12345678901234567890") in Base32
        const string rfcSecret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

        Assert.That(totp.ComputeCode(rfcSecret, DateTimeOffset.FromUnixTimeSeconds(59)), Is.EqualTo("287082"));
        Assert.That(totp.ComputeCode(rfcSecret, DateTimeOffset.FromUnixTimeSeconds(1111111109)), Is.EqualTo("081804"));

        // Verify ±60s clock drift acceptance and ±120s rejection
        var now = DateTimeOffset.UtcNow;
        var codeAtMinus50s = totp.ComputeCode(rfcSecret, now.AddSeconds(-50));
        var codeAtPlus50s = totp.ComputeCode(rfcSecret, now.AddSeconds(50));
        var codeAtMinus150s = totp.ComputeCode(rfcSecret, now.AddSeconds(-150));

        Assert.That(totp.VerifyCode(rfcSecret, codeAtMinus50s, now), Is.True);
        Assert.That(totp.VerifyCode(rfcSecret, codeAtPlus50s, now), Is.True);
        Assert.That(totp.VerifyCode(rfcSecret, codeAtMinus150s, now), Is.False);
    }

    [Test]
    public async Task StrictAccountIsolation_SeparateAccountsNeverSeeOrInterfereWithEachOther()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "https://terramind.iso.test",
                ["Jwt:Audience"] = "https://terramind.iso.test/api",
                ["Jwt:SigningKey"] = "TerraMind-Enterprise-Iso-HMAC-SHA512-Key-More-Than-64-Chars-2026!!",
                ["Security:EncryptionKey"] = "TerraMind-Iso-AES256-GCM-Key-2026!!"
            })
            .Build();

        var enc = new AesGcmEncryptionService(config);
        var opts = new DbContextOptionsBuilder<TerraMindDbContext>()
            .UseInMemoryDatabase($"IsolationDb_{Guid.NewGuid()}")
            .Options;
        await using var db = new TerraMindDbContext(opts, enc);

        var userA = new ApplicationUser { Id = Guid.NewGuid(), FullName = "User Alpha", Email = "alpha@terramind.ai", NormalizedEmail = "ALPHA@TERRAMIND.AI", Role = "Agronomist" };
        var userB = new ApplicationUser { Id = Guid.NewGuid(), FullName = "User Beta", Email = "beta@terramind.ai", NormalizedEmail = "BETA@TERRAMIND.AI", Role = "Admin" };
        db.Users.AddRange(userA, userB);
        db.AuditLogs.Add(new AuditLog { UserId = userA.Id, EventType = "ALPHA_SECRET_EVENT", Severity = "Info", StatusCode = 200, Details = "Private to Alpha" });
        await db.SaveChangesAsync();

        var ai = new StubAiClient();
        var pdf = new SoilReportPdfService();
        var soilCtrl = new SoilSamplesController(db, ai, pdf);

        // 1. User A creates a private soil sample
        AttachUser(soilCtrl, userA.Id, userA.Email, userA.Role);
        var createdObj = await soilCtrl.AnalyzeSoil(new AnalyzeSoilRequest
        {
            Region = "Alpha Secret Farm",
            Nitrogen = 90, Phosphorus = 45, Potassium = 40,
            Temperature = 25, Humidity = 75, Ph = 6.8, Rainfall = 180,
            Ec = 1.1, OrganicCarbon = 0.9, SoilTexture = "Loamy", Season = "Kharif"
        }, CancellationToken.None) as CreatedAtActionResult;
        Assert.That(createdObj, Is.Not.Null);
        var sampleAId = Guid.Parse(JsonDocument.Parse(JsonSerializer.Serialize(createdObj!.Value)).RootElement.GetProperty("Id").GetString()!);

        // 2. Switch to User B (even with Admin role!) — User B must have ZERO access to User A's records
        AttachUser(soilCtrl, userB.Id, userB.Email, userB.Role);

        var listB = await soilCtrl.List(ct: CancellationToken.None) as OkObjectResult;
        var listBJson = JsonDocument.Parse(JsonSerializer.Serialize(listB!.Value)).RootElement;
        Assert.That(listBJson.GetProperty("total").GetInt32(), Is.EqualTo(0), "User B must not see User A's samples in history.");

        Assert.That(await soilCtrl.GetById(sampleAId, CancellationToken.None), Is.TypeOf<NotFoundObjectResult>());
        Assert.That(await soilCtrl.Delete(sampleAId, CancellationToken.None), Is.TypeOf<NotFoundResult>());
        Assert.That(await soilCtrl.DownloadPdfReport(sampleAId, CancellationToken.None), Is.TypeOf<NotFoundResult>());
        Assert.That(await soilCtrl.FindSimilarSoilProfiles(sampleAId, 5, CancellationToken.None), Is.TypeOf<NotFoundResult>());

        // Vector search must only search User B's own records (0 matches)
        var vecB = await soilCtrl.VectorSearch(new VectorSearchRequest
        {
            Nitrogen = 90, Phosphorus = 45, Potassium = 40,
            Temperature = 25, Humidity = 75, Ph = 6.8, Rainfall = 180,
            Ec = 1.1, OrganicCarbon = 0.9, SoilTexture = "Loamy", Season = "Kharif", TopK = 5
        }, CancellationToken.None) as OkObjectResult;
        var vecBJson = JsonDocument.Parse(JsonSerializer.Serialize(vecB!.Value)).RootElement;
        Assert.That(vecBJson.GetProperty("matches").GetArrayLength(), Is.EqualTo(0), "Vector search must strictly isolate per account.");

        // Drift & Health must only reflect User B's own samples (0)
        var modelsCtrl = new ModelsController(ai, db);
        AttachUser(modelsCtrl, userB.Id, userB.Email, userB.Role);
        var driftB = await modelsCtrl.GetDataDrift(CancellationToken.None) as OkObjectResult;
        Assert.That(JsonSerializer.Serialize(driftB!.Value), Does.Contain("\"sample_count\":0"));

        var healthB = await modelsCtrl.GetSystemHealth(CancellationToken.None) as OkObjectResult;
        Assert.That(JsonSerializer.Serialize(healthB!.Value), Does.Contain("\"totalSoilSamples\":0"));

        // Audit logs must strictly isolate per account (User B must not see ALPHA_SECRET_EVENT)
        var secCtrl = new SecurityAuditController(db);
        AttachUser(secCtrl, userB.Id, userB.Email, userB.Role);
        var secB = await secCtrl.GetSecurityPosture(CancellationToken.None) as OkObjectResult;
        Assert.That(JsonSerializer.Serialize(secB!.Value), Does.Not.Contain("ALPHA_SECRET_EVENT"));
    }

    [Test]
    public async Task MfaRecoveryBackupCodes_MicrosoftOAuthProvider_And_PasswordResetFlow()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "https://terramind.mfa.test",
                ["Jwt:Audience"] = "https://terramind.mfa.test/api",
                ["Jwt:SigningKey"] = "TerraMind-Enterprise-Mfa-HMAC-SHA512-Key-More-Than-64-Chars-2026!!",
                ["Security:EncryptionKey"] = "TerraMind-Mfa-AES256-GCM-Key-2026!!",
                ["Authentication:Microsoft:ClientId"] = "ms-test-client",
                ["Authentication:Microsoft:ClientSecret"] = "ms-test-secret"
            })
            .Build();

        var enc = new AesGcmEncryptionService(config);
        var hasher = new PasswordHashingService();
        var jwt = new JwtTokenService(config);
        var totp = new TotpTwoFactorService();
        var opts = new DbContextOptionsBuilder<TerraMindDbContext>()
            .UseInMemoryDatabase($"MfaBackupDb_{Guid.NewGuid()}")
            .Options;
        await using var db = new TerraMindDbContext(opts, enc);

        var auth = new AuthController(db, hasher, jwt, totp, config)
        {
            ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext() }
        };

        // 1. Verify Microsoft OAuth is exposed in /providers
        var provRes = auth.GetExternalProviders() as OkObjectResult;
        Assert.That(provRes, Is.Not.Null);
        var provJson = JsonSerializer.Serialize(provRes!.Value);
        Assert.That(provJson, Does.Contain("/api/v1/auth/external/microsoft"));
        Assert.That(provJson, Does.Contain("\"enabled\":true"));

        // 2. Register user & activate QR TOTP 2FA -> receive 8 one-time recovery codes
        var regRes = (await auth.Register(new RegisterRequest
        {
            FullName = "Backup Test User",
            Email = "recovery@terramind.ai",
            Password = "InitialPassword@2026!"
        }, CancellationToken.None)).Result as CreatedAtActionResult;
        Assert.That(regRes, Is.Not.Null);
        var user = await db.Users.FirstAsync(u => u.Email == "recovery@terramind.ai");
        AttachUser(auth, user.Id, user.Email, user.Role);

        var setupRes = await auth.SetupTwoFactor(false, CancellationToken.None) as OkObjectResult;
        var secret = JsonDocument.Parse(JsonSerializer.Serialize(setupRes!.Value)).RootElement.GetProperty("secret").GetString()!;
        var liveOtp = totp.ComputeCode(secret);

        var enableRes = await auth.EnableTwoFactor(new TotpCodeRequest { Code = liveOtp }, CancellationToken.None) as OkObjectResult;
        Assert.That(enableRes, Is.Not.Null);
        var enableDoc = JsonDocument.Parse(JsonSerializer.Serialize(enableRes!.Value)).RootElement;
        var codes = enableDoc.GetProperty("recoveryCodes").EnumerateArray().Select(e => e.GetString()!).ToList();
        Assert.That(codes.Count, Is.EqualTo(8));

        // 3. Login using 1-time recovery backup code -> succeeds once, then rejected on replay
        var loginOk = (await auth.Login(new LoginRequest
        {
            Email = "recovery@terramind.ai",
            Password = "InitialPassword@2026!",
            TotpCode = codes[0]
        }, CancellationToken.None)).Result as OkObjectResult;
        Assert.That(loginOk, Is.Not.Null, "Valid 1-time recovery code must unlock MFA login.");

        var replayFail = (await auth.Login(new LoginRequest
        {
            Email = "recovery@terramind.ai",
            Password = "InitialPassword@2026!",
            TotpCode = codes[0]
        }, CancellationToken.None)).Result as UnauthorizedObjectResult;
        Assert.That(replayFail, Is.Not.Null, "Used recovery code must be consumed and rejected on replay.");

        // 4. Password Reset Request + Confirm
        Environment.SetEnvironmentVariable("ASPNETCORE_ENVIRONMENT", "Testing");
        var resetReq = await auth.RequestPasswordReset(new PasswordResetRequestDto { Email = "recovery@terramind.ai" }, CancellationToken.None) as OkObjectResult;
        var resetToken = JsonDocument.Parse(JsonSerializer.Serialize(resetReq!.Value)).RootElement.GetProperty("devResetToken").GetString()!;
        Assert.That(resetToken, Does.StartWith("TMR-"));

        var resetConfirm = await auth.ConfirmPasswordReset(new PasswordResetConfirmDto
        {
            Email = "recovery@terramind.ai",
            ResetToken = resetToken,
            NewPassword = "RotatedStrongPassword@2026!"
        }, CancellationToken.None) as OkObjectResult;
        Assert.That(resetConfirm, Is.Not.Null);

        // Login with new password + 2nd recovery code succeeds
        var loginNewPw = (await auth.Login(new LoginRequest
        {
            Email = "recovery@terramind.ai",
            Password = "RotatedStrongPassword@2026!",
            TotpCode = codes[1]
        }, CancellationToken.None)).Result as OkObjectResult;
        Assert.That(loginNewPw, Is.Not.Null);
    }

    [Test]
    public async Task ReportVerification_ReturnsTamperEvidentSha256WithoutLeakingPii()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Security:EncryptionKey"] = "TerraMind-Verify-AES256-GCM-Key-2026!!"
            })
            .Build();
        var enc = new AesGcmEncryptionService(config);
        var opts = new DbContextOptionsBuilder<TerraMindDbContext>()
            .UseInMemoryDatabase($"VerifyDb_{Guid.NewGuid()}")
            .Options;
        await using var db = new TerraMindDbContext(opts, enc);

        var sample = new SoilSample
        {
            UserId = Guid.NewGuid(),
            SampleCode = "TM-VERIFY-2026-777",
            Region = "Multan Canal Plot",
            Nitrogen = 88, Phosphorus = 44, Potassium = 42,
            Temperature = 26, Humidity = 70, Ph = 6.8, Rainfall = 140,
            Ec = 1.1, OrganicCarbon = 0.88, SoilTexture = "Loamy", Season = "Kharif",
            EncryptedFieldNotes = "TOP SECRET PRIVATE FARMER NOTE",
            FertilityClass = "Optimal",
            SoilHealthScore = 89.2,
            TopRecommendedCrop = "maize",
            QcStatus = "Expert_Approved"
        };
        db.SoilSamples.Add(sample);
        await db.SaveChangesAsync();

        var verifyCtrl = new VerifyController(db);
        var res = await verifyCtrl.VerifyReport("tm-verify-2026-777", CancellationToken.None) as OkObjectResult;
        Assert.That(res, Is.Not.Null);
        var json = JsonSerializer.Serialize(res!.Value);
        Assert.That(json, Does.Contain("\"verified\":true"));
        Assert.That(json, Does.Contain(ReportVerificationHelper.ComputeChecksum(sample)));
        Assert.That(json, Does.Not.Contain("TOP SECRET PRIVATE FARMER NOTE"), "Public verify endpoint must never leak private field notes.");

        // QuestPDF report embeds the tamper-evident verification matrix SVG cleanly
        var pdfBytes = new SoilReportPdfService().GenerateSoilReportPdf(sample, null);
        Assert.That(pdfBytes.Length, Is.GreaterThan(15_000));
    }

    private sealed class OfflineHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => throw new HttpRequestException("Simulated offline Python AI service.");
    }

    [Test]
    public async Task AdvisoryEngine_ReturnsImprovementSuggestions_AndAnswersFollowUpQuestions()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Gemini:ApiKey"] = "" })
            .Build();
        using var http = new HttpClient(new OfflineHandler()) { BaseAddress = new Uri("http://127.0.0.1:8001") };
        var client = new PythonAiClient(http, config, NullLogger<PythonAiClient>.Instance);

        var req = new AnalyzeSoilRequest
        {
            Region = "Faisalabad Canal Plot",
            Nitrogen = 92, Phosphorus = 48, Potassium = 42,
            Temperature = 27.3, Humidity = 74, Ph = 6.6, Rainfall = 135,
            Ec = 1.05, OrganicCarbon = 0.62, SoilTexture = "Clay", Season = "Kharif"
        };

        var result = await client.GenerateAdvisoryAsync(req, "How should I schedule drip fertigation and irrigation?", "en", "PKR", CancellationToken.None);
        Assert.That(result.Advisory.AdvisoryMarkdown, Does.Contain("Further Soil Improvement Plan"));
        Assert.That(result.Advisory.AdvisoryMarkdown, Does.Contain("Direct Answer to Your Follow-Up Question"));
        Assert.That(result.Advisory.AdvisoryMarkdown, Does.Contain("drip fertigation").IgnoreCase);

        var urduResult = await client.GenerateAdvisoryAsync(req, "کھاد کب اور کیسے ڈالیں؟", "ur", "PKR", CancellationToken.None);
        Assert.That(urduResult.Advisory.Language, Is.EqualTo("ur"));
        Assert.That(urduResult.Advisory.AdvisoryMarkdown, Does.Contain("آپ کے سوال کا مخصوص زرعی جواب"));
    }
}
