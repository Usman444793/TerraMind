using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;

namespace TerraMind.Server.Infrastructure.Observability;

/// <summary>
/// O(1) lock-free per-user cache version registry enabling instant tenant-scoped cache invalidation
/// across paginated lists and detail views without key enumeration or cross-account interference.
/// </summary>
public sealed class UserCacheVersionStore
{
    private readonly ConcurrentDictionary<Guid, long> _versions = new();

    public long GetVersion(Guid userId) => _versions.GetOrAdd(userId, 1L);

    public long InvalidateUser(Guid userId) => _versions.AddOrUpdate(userId, 2L, (_, cur) => cur + 1L);
}

public sealed class TelemetryMetricsStore
{
    private const int WindowSize = 1024;
    private readonly DateTime _startedUtc = DateTime.UtcNow;
    private readonly double[] _latencyRing = new double[WindowSize];
    private readonly double[] _dbLatencyRing = new double[WindowSize];
    private long _totalRequests;
    private long _totalErrors;
    private long _serverErrors5xx;
    private long _totalLatencyMsBits;
    private long _latencyCursor;
    private long _aiCallsTotal;
    private long _aiFallbackTotal;
    private long _unusualLabInputsTotal;
    private long _dbQueriesTotal;
    private long _dbLatencyMsBits;
    private long _dbLatencyCursor;
    private long _cacheHitsTotal;
    private long _cacheMissesTotal;

    public void Record(int statusCode, double elapsedMs)
    {
        Interlocked.Increment(ref _totalRequests);
        if (statusCode >= 400)
            Interlocked.Increment(ref _totalErrors);
        if (statusCode >= 500)
            Interlocked.Increment(ref _serverErrors5xx);
        Interlocked.Add(ref _totalLatencyMsBits, (long)(elapsedMs * 100));
        var slot = (int)((Interlocked.Increment(ref _latencyCursor) - 1) & (WindowSize - 1));
        _latencyRing[slot] = elapsedMs;
    }

    public void RecordAiInference(bool usedFallback)
    {
        Interlocked.Increment(ref _aiCallsTotal);
        if (usedFallback)
            Interlocked.Increment(ref _aiFallbackTotal);
    }

    public void RecordUnusualLabInput() => Interlocked.Increment(ref _unusualLabInputsTotal);

    public void RecordDbQuery(double elapsedMs)
    {
        Interlocked.Increment(ref _dbQueriesTotal);
        Interlocked.Add(ref _dbLatencyMsBits, (long)(elapsedMs * 100));
        var slot = (int)((Interlocked.Increment(ref _dbLatencyCursor) - 1) & (WindowSize - 1));
        _dbLatencyRing[slot] = elapsedMs;
    }

    public void RecordCacheAccess(bool hit)
    {
        if (hit) Interlocked.Increment(ref _cacheHitsTotal);
        else Interlocked.Increment(ref _cacheMissesTotal);
    }

    private static (double P50, double P95, double P99) ComputePercentiles(double[] ring, long count)
    {
        int n = (int)Math.Min(count, WindowSize);
        if (n <= 0) return (0.0, 0.0, 0.0);
        var copy = new double[n];
        Array.Copy(ring, copy, n);
        Array.Sort(copy);
        static double Pick(double[] arr, double q)
        {
            int idx = Math.Clamp((int)Math.Ceiling(q * arr.Length) - 1, 0, arr.Length - 1);
            return Math.Round(arr[idx], 2);
        }
        return (Pick(copy, 0.50), Pick(copy, 0.95), Pick(copy, 0.99));
    }

    public object GetSnapshot()
    {
        var total = Interlocked.Read(ref _totalRequests);
        var errors = Interlocked.Read(ref _totalErrors);
        var errors5xx = Interlocked.Read(ref _serverErrors5xx);
        var avgMs = total > 0 ? (Interlocked.Read(ref _totalLatencyMsBits) / 100.0) / total : 0.0;
        var errorRatePct = total > 0 ? Math.Round(100.0 * errors / total, 2) : 0.0;
        var (p50, p95, p99) = ComputePercentiles(_latencyRing, Interlocked.Read(ref _latencyCursor));

        var aiCalls = Interlocked.Read(ref _aiCallsTotal);
        var aiFallbacks = Interlocked.Read(ref _aiFallbackTotal);
        var aiFallbackPct = aiCalls > 0 ? Math.Round(100.0 * aiFallbacks / aiCalls, 2) : 0.0;
        var unusualLab = Interlocked.Read(ref _unusualLabInputsTotal);

        var dbTotal = Interlocked.Read(ref _dbQueriesTotal);
        var dbAvgMs = dbTotal > 0 ? (Interlocked.Read(ref _dbLatencyMsBits) / 100.0) / dbTotal : 0.0;
        var (_, dbP95, _) = ComputePercentiles(_dbLatencyRing, Interlocked.Read(ref _dbLatencyCursor));

        var cacheHits = Interlocked.Read(ref _cacheHitsTotal);
        var cacheMisses = Interlocked.Read(ref _cacheMissesTotal);
        var cacheTotal = cacheHits + cacheMisses;
        var cacheHitRatePct = cacheTotal > 0 ? Math.Round(100.0 * cacheHits / cacheTotal, 2) : 0.0;

        return new
        {
            started_utc = _startedUtc,
            uptime_seconds = Math.Round((DateTime.UtcNow - _startedUtc).TotalSeconds, 1),
            requests_total = total,
            errors_4xx_5xx_total = errors,
            errors_5xx_total = errors5xx,
            error_rate_pct = errorRatePct,
            avg_latency_ms = Math.Round(avgMs, 2),
            p50_latency_ms = p50,
            p95_latency_ms = p95,
            p99_latency_ms = p99,
            ai_calls_total = aiCalls,
            ai_fallback_total = aiFallbacks,
            ai_fallback_rate_pct = aiFallbackPct,
            unusual_lab_inputs_total = unusualLab,
            db_queries_tracked = dbTotal,
            db_avg_latency_ms = Math.Round(dbAvgMs, 2),
            db_p95_latency_ms = dbP95,
            cache_hits_total = cacheHits,
            cache_misses_total = cacheMisses,
            cache_hit_rate_pct = cacheHitRatePct
        };
    }

    public string RenderPrometheusText()
    {
        var total = Interlocked.Read(ref _totalRequests);
        var errors = Interlocked.Read(ref _totalErrors);
        var errors5xx = Interlocked.Read(ref _serverErrors5xx);
        var avgMs = total > 0 ? (Interlocked.Read(ref _totalLatencyMsBits) / 100.0) / total : 0.0;
        var (p50, p95, p99) = ComputePercentiles(_latencyRing, Interlocked.Read(ref _latencyCursor));
        var aiCalls = Interlocked.Read(ref _aiCallsTotal);
        var aiFallbacks = Interlocked.Read(ref _aiFallbackTotal);
        var unusualLab = Interlocked.Read(ref _unusualLabInputsTotal);
        var dbTotal = Interlocked.Read(ref _dbQueriesTotal);
        var dbAvgMs = dbTotal > 0 ? (Interlocked.Read(ref _dbLatencyMsBits) / 100.0) / dbTotal : 0.0;

        var sb = new StringBuilder();
        sb.AppendLine("# HELP terramind_server_requests_total Total HTTP requests processed by TerraMind.Server");
        sb.AppendLine("# TYPE terramind_server_requests_total counter");
        sb.AppendLine($"terramind_server_requests_total {total}");
        sb.AppendLine("# HELP terramind_server_errors_total Total 4xx/5xx responses");
        sb.AppendLine("# TYPE terramind_server_errors_total counter");
        sb.AppendLine($"terramind_server_errors_total {errors}");
        sb.AppendLine("# HELP terramind_server_errors_5xx_total Total 5xx server failure responses");
        sb.AppendLine("# TYPE terramind_server_errors_5xx_total counter");
        sb.AppendLine($"terramind_server_errors_5xx_total {errors5xx}");
        sb.AppendLine("# HELP terramind_server_avg_latency_ms Average request latency in milliseconds");
        sb.AppendLine("# TYPE terramind_server_avg_latency_ms gauge");
        sb.AppendLine($"terramind_server_avg_latency_ms {avgMs:F2}");
        sb.AppendLine("# HELP terramind_server_latency_ms Request latency percentiles in milliseconds");
        sb.AppendLine("# TYPE terramind_server_latency_ms summary");
        sb.AppendLine($"terramind_server_latency_ms{{quantile=\"0.5\"}} {p50:F2}");
        sb.AppendLine($"terramind_server_latency_ms{{quantile=\"0.95\"}} {p95:F2}");
        sb.AppendLine($"terramind_server_latency_ms{{quantile=\"0.99\"}} {p99:F2}");
        sb.AppendLine("# HELP terramind_ai_calls_total Total AI prediction and advisory invocations");
        sb.AppendLine("# TYPE terramind_ai_calls_total counter");
        sb.AppendLine($"terramind_ai_calls_total {aiCalls}");
        sb.AppendLine("# HELP terramind_ai_fallback_total Total AI invocations served by deterministic C# fallback");
        sb.AppendLine("# TYPE terramind_ai_fallback_total counter");
        sb.AppendLine($"terramind_ai_fallback_total {aiFallbacks}");
        sb.AppendLine("# HELP terramind_unusual_lab_inputs_total Total OUT_OF_DOMAIN / EXPERT_REVIEW / implausible lab submissions");
        sb.AppendLine("# TYPE terramind_unusual_lab_inputs_total counter");
        sb.AppendLine($"terramind_unusual_lab_inputs_total {unusualLab}");
        sb.AppendLine("# HELP terramind_db_avg_latency_ms Average tracked PostgreSQL write/query latency in ms");
        sb.AppendLine("# TYPE terramind_db_avg_latency_ms gauge");
        var cacheHits = Interlocked.Read(ref _cacheHitsTotal);
        var cacheMisses = Interlocked.Read(ref _cacheMissesTotal);
        sb.AppendLine($"terramind_db_avg_latency_ms {dbAvgMs:F2}");
        sb.AppendLine($"terramind_db_queries_tracked_total {dbTotal}");
        sb.AppendLine($"terramind_memory_cache_hits_total {cacheHits}");
        sb.AppendLine($"terramind_memory_cache_misses_total {cacheMisses}");
        return sb.ToString();
    }
}
public sealed class ObservabilityMiddleware(RequestDelegate next, TelemetryMetricsStore metrics)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers["X-Correlation-ID"].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId) || correlationId.Length > 64)
            correlationId = Guid.NewGuid().ToString("N");
        context.Items["CorrelationId"] = correlationId;
        var sw = Stopwatch.StartNew();
        context.Response.OnStarting(() =>
        {
            context.Response.Headers["X-Correlation-ID"] = correlationId;
            context.Response.Headers["X-Response-Time-Ms"] = sw.Elapsed.TotalMilliseconds.ToString("F2");
            return Task.CompletedTask;
        });
        await next(context);
        sw.Stop();
        metrics.Record(context.Response.StatusCode, sw.Elapsed.TotalMilliseconds);
    }
}
