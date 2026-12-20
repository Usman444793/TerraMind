using System.Diagnostics;
using System.Text;

namespace TerraMind.Server.Infrastructure.Observability;

public sealed class TelemetryMetricsStore
{
    private long _totalRequests;
    private long _totalErrors;
    private long _totalLatencyMsBits;

    public void Record(int statusCode, double elapsedMs)
    {
        Interlocked.Increment(ref _totalRequests);
        if (statusCode >= 400)
            Interlocked.Increment(ref _totalErrors);
        Interlocked.Add(ref _totalLatencyMsBits, (long)(elapsedMs * 100));
    }

    public string RenderPrometheusText()
    {
        var total = Interlocked.Read(ref _totalRequests);
        var errors = Interlocked.Read(ref _totalErrors);
        var avgMs = total > 0 ? (Interlocked.Read(ref _totalLatencyMsBits) / 100.0) / total : 0.0;

        var sb = new StringBuilder();
        sb.AppendLine("# HELP terramind_server_requests_total Total HTTP requests processed by TerraMind.Server");
        sb.AppendLine("# TYPE terramind_server_requests_total counter");
        sb.AppendLine($"terramind_server_requests_total {total}");
        sb.AppendLine("# HELP terramind_server_errors_total Total 4xx/5xx responses");
        sb.AppendLine("# TYPE terramind_server_errors_total counter");
        sb.AppendLine($"terramind_server_errors_total {errors}");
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
