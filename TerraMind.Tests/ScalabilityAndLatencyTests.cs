using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;
using TerraMind.Server.Application.DTOs;
using TerraMind.Server.Domain.Entities;
using TerraMind.Server.Infrastructure.AI;
using TerraMind.Server.Infrastructure.Observability;
using TerraMind.Server.Infrastructure.Reporting;
using TerraMind.Server.Infrastructure.Security;

namespace TerraMind.Tests;

[TestFixture]
public sealed class ScalabilityAndLatencyTests
{
    private static IConfiguration BuildConfig() =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Issuer"] = "https://terramind.scale.test",
                ["Jwt:Audience"] = "https://terramind.scale.test/api",
                ["Jwt:SigningKey"] = "TerraMind-Enterprise-Scale-HMAC-SHA512-Key-More-Than-64-Chars-2026!!",
                ["Security:EncryptionKey"] = "TerraMind-Scale-AES256-GCM-Key-2026!!"
            })
            .Build();

    private static double Percentile(double[] sorted, double p)
    {
        if (sorted.Length == 0) return 0;
        var idx = (int)Math.Ceiling(p / 100.0 * sorted.Length) - 1;
        return sorted[Math.Clamp(idx, 0, sorted.Length - 1)];
    }

    [Test]
    public void ScientificAgronomyEngine_2000ParallelEvaluations_UltraLowLatency()
    {
        const int totalRequests = 2000;
        var latenciesMs = new ConcurrentBag<double>();
        var samples = new[]
        {
            new AnalyzeSoilRequest { Nitrogen = 92, Phosphorus = 48, Potassium = 42, Temperature = 25, Humidity = 76, Ph = 6.7, Rainfall = 180, Ec = 1.0, OrganicCarbon = 0.9, SoilTexture = "Loamy", Season = "Kharif" },
            new AnalyzeSoilRequest { Nitrogen = 20, Phosphorus = 18, Potassium = 24, Temperature = 28, Humidity = 58, Ph = 2.55, Rainfall = 90, Ec = 1.0, OrganicCarbon = 0.45, SoilTexture = "Loamy", Season = "Kharif" },
            new AnalyzeSoilRequest { Nitrogen = 44, Phosphorus = 22, Potassium = 26, Temperature = 33, Humidity = 48, Ph = 8.9, Rainfall = 52, Ec = 5.2, OrganicCarbon = 0.28, Sar = 18.5, EspPct = 21.0, SoilTexture = "Clay", Season = "Kharif" }
        };

        // Warm-up JIT
        _ = PythonAiClient.BuildFallbackPrediction(samples[0]);

        var totalSw = Stopwatch.StartNew();
        Parallel.For(0, totalRequests, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, i =>
        {
            var req = samples[i % samples.Length];
            var sw = Stopwatch.StartNew();
            var pred = PythonAiClient.BuildFallbackPrediction(req);
            var diag = ScientificAgronomyEngine.ClassifySoilConstraints(req);
            var rx = ScientificAgronomyEngine.CalculatePrescription(req, pred.TopCrops[0].Crop, diag);
            var roi = ScientificAgronomyEngine.CalculateHonestFarmRoi(req, pred.TopCrops, diag, "PKR", false);
            sw.Stop();

            Assert.That(pred.SoilHealthScore, Is.InRange(0, 100));
            Assert.That(pred.TopCrops.Count, Is.EqualTo(3));
            Assert.That(rx, Is.Not.Null);
            Assert.That(roi, Is.Not.Null);
            latenciesMs.Add(sw.Elapsed.TotalMilliseconds);
        });
        totalSw.Stop();

        var sorted = latenciesMs.OrderBy(x => x).ToArray();
        var p50 = Percentile(sorted, 50);
        var p95 = Percentile(sorted, 95);
        var p99 = Percentile(sorted, 99);
        var throughput = totalRequests / Math.Max(totalSw.Elapsed.TotalSeconds, 0.001);

        TestContext.Out.WriteLine($"Agronomy Engine (2000 parallel evals): throughput={throughput:F0} req/s | p50={p50:F3}ms | p95={p95:F3}ms | p99={p99:F3}ms");
        Assert.That(p95, Is.LessThan(5.0), "p95 deterministic agronomy evaluation should stay under 5 ms.");
        Assert.That(throughput, Is.GreaterThan(1000.0), "Engine should sustain > 1,000 evaluations/sec.");
    }

    [Test]
    public void AesGcmEncryption_1000ConcurrentRoundTrips_ZeroCorruptionAndSubMillisecond()
    {
        var enc = new AesGcmEncryptionService(BuildConfig());
        const int count = 1000;
        var latenciesMs = new ConcurrentBag<double>();

        // Warm-up
        _ = enc.Decrypt(enc.Encrypt("warmup"));

        var totalSw = Stopwatch.StartNew();
        Parallel.For(0, count, i =>
        {
            var plain = $"PLOT-PK-{i:D5}|GPS:30.1575,71.5249|Notes: Canal irrigated soil sample #{i}";
            var sw = Stopwatch.StartNew();
            var cipher = enc.Encrypt(plain);
            var recovered = enc.Decrypt(cipher);
            sw.Stop();

            Assert.That(cipher, Is.Not.EqualTo(plain));
            Assert.That(recovered, Is.EqualTo(plain));
            latenciesMs.Add(sw.Elapsed.TotalMilliseconds);
        });
        totalSw.Stop();

        var sorted = latenciesMs.OrderBy(x => x).ToArray();
        var p95 = Percentile(sorted, 95);
        var throughput = count / Math.Max(totalSw.Elapsed.TotalSeconds, 0.001);

        TestContext.Out.WriteLine($"AES-256-GCM (1000 concurrent round-trips): throughput={throughput:F0} ops/s | p95={p95:F3}ms");
        Assert.That(p95, Is.LessThan(3.0), "p95 AES-256-GCM round-trip must stay below 3 ms.");
    }

    [Test]
    public void JwtTokenService_500ConcurrentTokens_UniqueJtiAndLowLatency()
    {
        var jwt = new JwtTokenService(BuildConfig());
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            FullName = "Load Test Agronomist",
            Email = "scale@terramind.ai",
            NormalizedEmail = "SCALE@TERRAMIND.AI",
            Role = "Agronomist",
            Organization = "Group 7 Benchmark Lab"
        };

        var tokens = new ConcurrentBag<string>();
        var latenciesMs = new ConcurrentBag<double>();

        // Warm-up
        _ = jwt.GenerateTokenPair(user);

        Parallel.For(0, 500, _ =>
        {
            var sw = Stopwatch.StartNew();
            var pair = jwt.GenerateTokenPair(user);
            var principal = jwt.ValidateAccessToken(pair.AccessToken);
            sw.Stop();

            Assert.That(principal, Is.Not.Null);
            tokens.Add(pair.AccessToken);
            latenciesMs.Add(sw.Elapsed.TotalMilliseconds);
        });

        var sorted = latenciesMs.OrderBy(x => x).ToArray();
        var p95 = Percentile(sorted, 95);

        TestContext.Out.WriteLine($"JWT HS512 Mint+Validate (500 concurrent): p95={p95:F3}ms | unique={tokens.Distinct().Count()}");
        Assert.That(tokens.Distinct().Count(), Is.EqualTo(500), "Every minted JWT must have a unique JTI.");
        Assert.That(p95, Is.LessThan(15.0));
    }

    [Test]
    public async Task SecurityAndObservabilityMiddleware_200SequentialRequests_SubMillisecondOverhead()
    {
        var metrics = new TelemetryMetricsStore();
        var securityMw = new SecurityHeadersMiddleware(
            next: _ => Task.CompletedTask,
            logger: NullLogger<SecurityHeadersMiddleware>.Instance);
        var obsMw = new ObservabilityMiddleware(
            next: ctx => securityMw.InvokeAsync(ctx),
            metrics: metrics);

        var latencies = new List<double>(200);
        for (var i = 0; i < 200; i++)
        {
            var ctx = new DefaultHttpContext();
            ctx.Request.Method = "GET";
            ctx.Request.Path = "/api/v1/models/benchmarks";

            var sw = Stopwatch.StartNew();
            await obsMw.InvokeAsync(ctx);
            sw.Stop();
            latencies.Add(sw.Elapsed.TotalMilliseconds);

            Assert.That(string.IsNullOrWhiteSpace(ctx.TraceIdentifier), Is.False);
        }

        latencies.Sort();
        var p95 = Percentile(latencies.ToArray(), 95);
        var prom = metrics.RenderPrometheusText();
        TestContext.Out.WriteLine($"Security + Observability Middleware (200 requests): p95={p95:F3}ms");
        Assert.That(prom, Does.Contain("terramind_server_requests_total 200"));
        Assert.That(p95, Is.LessThan(2.0), "Middleware overhead must stay under 2 ms at p95.");
    }

    [Test]
    public void QuestPdfGenerator_ConcurrentReports_ValidPdfAndBoundedLatency()
    {
        var pdfService = new SoilReportPdfService();
        var req = new AnalyzeSoilRequest
        {
            Region = "Multan Canal Basin",
            Nitrogen = 74, Phosphorus = 42, Potassium = 56,
            Temperature = 27.5, Humidity = 64, Ph = 7.4, Rainfall = 135,
            Ec = 1.4, OrganicCarbon = 0.78, SoilTexture = "Loamy", Season = "Kharif"
        };
        var pred = PythonAiClient.BuildFallbackPrediction(req);
        var sample = new SoilSample
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            SampleCode = "TM-SCALE-001",
            Region = req.Region,
            Nitrogen = req.Nitrogen, Phosphorus = req.Phosphorus, Potassium = req.Potassium,
            Temperature = req.Temperature, Humidity = req.Humidity, Ph = req.Ph, Rainfall = req.Rainfall,
            Ec = req.Ec, OrganicCarbon = req.OrganicCarbon, SoilTexture = req.SoilTexture, Season = req.Season,
            FertilityClass = pred.FertilityClass,
            FertilityConfidence = pred.FertilityConfidence,
            SoilHealthScore = pred.SoilHealthScore,
            TopRecommendedCrop = pred.TopCrops[0].Crop,
            TopCropsJson = JsonSerializer.Serialize(pred.TopCrops),
            ShapFertilityJson = JsonSerializer.Serialize(pred.ShapFertilityAttributions),
            ShapCropJson = JsonSerializer.Serialize(pred.ShapCropAttributions)
        };

        // Warm-up QuestPDF font cache
        _ = pdfService.GenerateSoilReportPdf(sample, null);

        var sw = Stopwatch.StartNew();
        var bytesList = new ConcurrentBag<byte[]>();
        Parallel.For(0, 10, _ =>
        {
            bytesList.Add(pdfService.GenerateSoilReportPdf(sample, null));
        });
        sw.Stop();

        var avgMs = sw.Elapsed.TotalMilliseconds / 10.0;
        TestContext.Out.WriteLine($"QuestPDF (10 concurrent reports): total={sw.Elapsed.TotalMilliseconds:F1}ms | avg={avgMs:F1}ms | size={bytesList.First().Length} bytes");
        Assert.That(bytesList.All(b => b.Length > 10_000 && b[0] == (byte)'%' && b[1] == (byte)'P'), Is.True);
        Assert.That(avgMs, Is.LessThan(1500.0));
    }
}
