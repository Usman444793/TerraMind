using System.Diagnostics;
using System.Text;

namespace TerraMind.Server.Infrastructure.Observability;

public sealed class TelemetryMetricsStore
{
    private readonly DateTime _startedUtc = DateTime.UtcNow;
    private long _totalRequests;
    private long _totalErrors;
    private long _serverErrors5xx;
    private long _totalLatencyMsBits;

    public void Record(int statusCode, double elapsedMs)
    {
        Interlocked.Increment(ref _totalRequests);
        if (statusCode >= 400)
            Interlocked.Increment(ref _totalErrors);
        if (statusCode >= 500)
            Interlocked.Increment(ref _serverErrors5xx);
        Interlocked.Add(ref _totalLatencyMsBits, (long)(elapsedMs * 100));
    }

    public object GetSnapshot()
    {
        var total = Interlocked.Read(ref _totalRequests);
        var errors = Interlocked.Read(ref _totalErrors);
        var errors5xx = Interlocked.Read(ref _serverErrors5xx);
        var avgMs = total > 0 ? (Interlocked.Read(ref _totalLatencyMsBits) / 100.0) / total : 0.0;
        var errorRatePct = total > 0 ? Math.Round(100.0 * errors / total, 2) : 0.0;
        return new
        {
            started_utc = _startedUtc,
            uptime_seconds = Math.Round((DateTime.UtcNow - _startedUtc).TotalSeconds, 1),
            requests_total = total,
            errors_4xx_5xx_total = errors,
            errors_5xx_total = errors5xx,
            error_rate_pct = errorRatePct,
            avg_latency_ms = Math.Round(avgMs, 2)
        };
    }

    public string RenderPrometheusText()
    {
        var total = Interlocked.Read(ref _totalRequests);
        var errors = Interlocked.Read(ref _totalErrors);
        var errors5xx = Interlocked.Read(ref _serverErrors5xx);
        var avgMs = total > 0 ? (Interlocked.Read(ref _totalLatencyMsBits) / 100.0) / total : 0.0;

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
