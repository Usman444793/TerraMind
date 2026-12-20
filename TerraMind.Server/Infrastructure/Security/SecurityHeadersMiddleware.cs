namespace TerraMind.Server.Infrastructure.Security;
public sealed class SecurityHeadersMiddleware(RequestDelegate next, ILogger<SecurityHeadersMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var rawQuery = context.Request.QueryString.Value;
        if (!string.IsNullOrEmpty(rawQuery))
        {
            var decodedQuery = Uri.UnescapeDataString(rawQuery);
            if (InputSanitizer.ContainsXssPayload(decodedQuery) || InputSanitizer.ContainsSqlInjectionSignature(decodedQuery))
            {
                logger.LogWarning(
                    "Blocked suspicious request probe from {Ip} on {Path}",
                    context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    context.Request.Path);
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsJsonAsync(new
                {
                    error = "SecurityPolicyViolation",
                    message = "Request rejected by TerraMind input security filter."
                });
                return;
            }
        }
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.Remove("Server");
            headers.Remove("X-Powered-By");

            headers["X-Content-Type-Options"] = "nosniff";
            headers["X-Frame-Options"] = "DENY";
            headers["X-XSS-Protection"] = "0"; // Modern browsers rely on strict CSP
            headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=(self), payment=(), usb=()";
            headers["Cross-Origin-Opener-Policy"] = "same-origin-allow-popups";
            headers["Cross-Origin-Resource-Policy"] = "same-origin";
            headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains; preload";
            headers["Content-Security-Policy"] =
                "default-src 'self'; " +
                "script-src 'self'; " +
                "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
                "font-src 'self' https://fonts.gstatic.com data:; " +
                "img-src 'self' data: blob: https:; " +
                "connect-src 'self' https://localhost:* http://localhost:* wss://localhost:*; " +
                "frame-ancestors 'none'; " +
                "base-uri 'self'; " +
                "form-action 'self';";
            return Task.CompletedTask;
        });
        await next(context);
    }
}
