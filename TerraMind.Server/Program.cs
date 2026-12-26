using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.Facebook;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using TerraMind.Server.Infrastructure.AI;
using TerraMind.Server.Infrastructure.Observability;
using TerraMind.Server.Infrastructure.Persistence;
using TerraMind.Server.Infrastructure.Reporting;
using TerraMind.Server.Infrastructure.Security;

var builder = WebApplication.CreateBuilder(args);

// Kestrel DoS, Slowloris & High-Concurrency Low-Latency Tuning
builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 10 * 1024 * 1024; // 10 MB cap
    options.Limits.RequestHeadersTimeout = TimeSpan.FromSeconds(20);
    options.Limits.KeepAliveTimeout = TimeSpan.FromSeconds(60);
    options.Limits.MaxConcurrentConnections = 2000;
    options.Limits.MaxConcurrentUpgradedConnections = 2000;
});

// Low-Latency Brotli + Gzip Response Compression (cuts JSON/HTML/JS payload by 65-80%)
builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat([
        "application/json",
        "application/javascript",
        "image/svg+xml",
        "text/plain"
    ]);
});
builder.Services.Configure<BrotliCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(opt => opt.Level = CompressionLevel.Fastest);

// Bounded In-Memory Caching (SizeLimit protects 512 MB Render containers from OOM while delivering <1ms hits)
builder.Services.AddMemoryCache(options =>
{
    options.SizeLimit = 2048;
    options.CompactionPercentage = 0.25;
});
builder.Services.AddSingleton<UserCacheVersionStore>();

// Sub-millisecond Output Caching for public reference & governance endpoints
builder.Services.AddOutputCache(options =>
{
    options.AddPolicy("public-fast-5m", policy => policy.Expire(TimeSpan.FromMinutes(5)));
});

// Core Security & Observability Singletons
builder.Services.AddSingleton<IAtRestEncryptionService, AesGcmEncryptionService>();
builder.Services.AddSingleton<IPasswordHashingService, PasswordHashingService>();
builder.Services.AddSingleton<IJwtTokenService, JwtTokenService>();
builder.Services.AddSingleton<ITotpTwoFactorService, TotpTwoFactorService>();
builder.Services.AddSingleton<ISoilReportPdfService, SoilReportPdfService>();
builder.Services.AddSingleton<TelemetryMetricsStore>();

// Database: PostgreSQL + pgvector (supports both Npgsql format AND Neon/Render postgresql:// URIs!)
var useInMemory = builder.Configuration.GetValue<bool>("Database:UseInMemory");
var rawConnectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? Environment.GetEnvironmentVariable("TERRAMIND_DB_CONNECTION")
    ?? Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? "Host=localhost;Port=5432;Database=terramind;Username=postgres;Password=postgres";
var connectionString = NormalizePostgresConnectionString(rawConnectionString);

if (useInMemory)
{
    var dbName = builder.Configuration["Database:InMemoryName"] ?? "TerraMindTestDb";
    builder.Services.AddDbContext<TerraMindDbContext>(opt => opt.UseInMemoryDatabase(dbName));
}
else
{
    builder.Services.AddDbContext<TerraMindDbContext>(opt =>
    {
        opt.UseNpgsql(connectionString, npgsql =>
        {
            npgsql.EnableRetryOnFailure(3);
            npgsql.CommandTimeout(30);
        });
        opt.ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning));
    });
}

// Resilient Pooled HttpClient -> Python FastAPI ML/SHAP/Gemini/MCP Microservice
builder.Services.AddHttpClient<IPythonAiClient, PythonAiClient>(client =>
{
    var baseUrl = builder.Configuration["AiService:BaseUrl"]
        ?? Environment.GetEnvironmentVariable("TERRAMIND_AI_URL")
        ?? "http://localhost:8001";
    client.BaseAddress = new Uri(baseUrl);
    client.Timeout = TimeSpan.FromSeconds(45);
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(2),
    PooledConnectionIdleTimeout = TimeSpan.FromMinutes(1),
    MaxConnectionsPerServer = 100,
    AutomaticDecompression = DecompressionMethods.Brotli | DecompressionMethods.GZip
});

// Pooled HttpClient for global Open-Meteo geocoding (eliminates per-request socket exhaustion)
builder.Services.AddHttpClient("GeoSearch", client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
    client.DefaultRequestHeaders.UserAgent.ParseAdd("TerraMind-AcademicSoilPlatform/2.0 (contact: agronomist@terramind.ai)");
})
.ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
{
    PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    MaxConnectionsPerServer = 32,
    AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
});

// JWT + External OAuth 2.0 (Google & Meta/Facebook) Authentication
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "https://terramind.enterprise";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "https://terramind.enterprise/api";
var jwtSecret = builder.Configuration["Jwt:SigningKey"]
    ?? Environment.GetEnvironmentVariable("TERRAMIND_JWT_SECRET")
    ?? "TerraMind-Enterprise-Super-Secret-HMAC-SHA512-Signing-Key-Min-64-Chars-2026!!";
var jwtKeyBytes = jwtSecret.Length >= 64
    ? Encoding.UTF8.GetBytes(jwtSecret)
    : SHA512.HashData(Encoding.UTF8.GetBytes(jwtSecret));

var authBuilder = builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultSignInScheme = "ExternalCookie";
    })
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing");
        options.SaveToken = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(jwtKeyBytes),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha512]
        };
    })
    .AddCookie("ExternalCookie", options =>
    {
        options.Cookie.Name = "tm_external_oauth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
    });

var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (!string.IsNullOrWhiteSpace(googleClientId) && !string.IsNullOrWhiteSpace(googleClientSecret))
{
    authBuilder.AddGoogle(GoogleDefaults.AuthenticationScheme, options =>
    {
        options.ClientId = googleClientId;
        options.ClientSecret = googleClientSecret;
        options.SignInScheme = "ExternalCookie";
        options.SaveTokens = false;
    });
}

var metaAppId = builder.Configuration["Authentication:Facebook:AppId"];
var metaAppSecret = builder.Configuration["Authentication:Facebook:AppSecret"];
if (!string.IsNullOrWhiteSpace(metaAppId) && !string.IsNullOrWhiteSpace(metaAppSecret))
{
    authBuilder.AddFacebook(FacebookDefaults.AuthenticationScheme, options =>
    {
        options.AppId = metaAppId;
        options.AppSecret = metaAppSecret;
        options.SignInScheme = "ExternalCookie";
        options.SaveTokens = false;
    });
}

// Microsoft Entra ID / Personal Microsoft Account OAuth 2.0 (v2.0 + Microsoft Graph /v1.0/me)
var msClientId = builder.Configuration["Authentication:Microsoft:ClientId"];
var msClientSecret = builder.Configuration["Authentication:Microsoft:ClientSecret"];
if (!string.IsNullOrWhiteSpace(msClientId) && !string.IsNullOrWhiteSpace(msClientSecret))
{
    authBuilder.AddOAuth("Microsoft", options =>
    {
        options.ClientId = msClientId;
        options.ClientSecret = msClientSecret;
        options.CallbackPath = new PathString("/signin-microsoft");
        options.AuthorizationEndpoint = "https://login.microsoftonline.com/common/oauth2/v2.0/authorize";
        options.TokenEndpoint = "https://login.microsoftonline.com/common/oauth2/v2.0/token";
        options.UserInformationEndpoint = "https://graph.microsoft.com/v1.0/me";
        options.SignInScheme = "ExternalCookie";
        options.SaveTokens = false;
        options.UsePkce = true;
        options.Scope.Add("openid");
        options.Scope.Add("profile");
        options.Scope.Add("email");
        options.Scope.Add("User.Read");
        options.ClaimActions.MapJsonKey(ClaimTypes.NameIdentifier, "id");
        options.ClaimActions.MapJsonKey(ClaimTypes.Name, "displayName");
        options.ClaimActions.MapJsonKey(ClaimTypes.Email, "mail");
        options.Events = new OAuthEvents
        {
            OnCreatingTicket = async ctx =>
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, ctx.Options.UserInformationEndpoint);
                req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", ctx.AccessToken);
                using var resp = await ctx.Backchannel.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ctx.HttpContext.RequestAborted);
                resp.EnsureSuccessStatusCode();
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ctx.HttpContext.RequestAborted));
                ctx.RunClaimActions(doc.RootElement);
                if (ctx.Identity?.FindFirst(ClaimTypes.Email) is null
                    && doc.RootElement.TryGetProperty("userPrincipalName", out var upn)
                    && !string.IsNullOrWhiteSpace(upn.GetString()))
                {
                    ctx.Identity?.AddClaim(new Claim(ClaimTypes.Email, upn.GetString()!));
                }
            }
        };
    });
}

builder.Services.AddAuthorization();

// Partitioned Rate Limiting (DoS & Brute-Force Protection)
var authPermitLimit = builder.Configuration.GetValue<int?>("Security:AuthRateLimitPerMinute") ?? 15;
var aiPermitLimit = builder.Configuration.GetValue<int?>("Security:AiRateLimitPerMinute") ?? 30;
var globalPermitLimit = builder.Configuration.GetValue<int?>("Security:GlobalRateLimitPerMinute") ?? 180;

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (ctx, ct) =>
    {
        ctx.HttpContext.Response.Headers.RetryAfter = "60";
        await ctx.HttpContext.Response.WriteAsJsonAsync(new
        {
            error = "RateLimitExceeded",
            message = "Too many requests detected by TerraMind DoS shield. Please slow down."
        }, ct);
    };

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "global",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = globalPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));

    options.AddPolicy("auth-strict", httpContext =>
        RateLimitPartition.GetSlidingWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "auth",
            factory: _ => new SlidingWindowRateLimiterOptions
            {
                AutoReplenishment = true,
                PermitLimit = authPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 4,
                QueueLimit = 0
            }));

    options.AddPolicy("ai-inference", httpContext =>
        RateLimitPartition.GetTokenBucketLimiter(
            partitionKey: httpContext.User.Identity?.Name ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "ai",
            factory: _ => new TokenBucketRateLimiterOptions
            {
                AutoReplenishment = true,
                TokenLimit = aiPermitLimit,
                TokensPerPeriod = Math.Max(5, aiPermitLimit / 2),
                ReplenishmentPeriod = TimeSpan.FromSeconds(30),
                QueueLimit = 2
            }));
});

// Strict CORS Allowlist
var allowedOrigins = builder.Configuration.GetSection("Security:AllowedOrigins").Get<string[]>()
    ?? ["https://localhost:57394", "http://localhost:57394", "https://localhost:7273", "http://localhost:5159"];

builder.Services.AddCors(options =>
{
    options.AddPolicy("TerraMindStrictCors", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowCredentials()
              .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")
              .WithHeaders("Authorization", "Content-Type", "X-Requested-With");
    });
});

builder.Services.AddHsts(options =>
{
    options.Preload = true;
    options.IncludeSubDomains = true;
    options.MaxAge = TimeSpan.FromDays(365);
});

builder.Services.AddControllers();
builder.Services.AddOpenApi();

var app = builder.Build();

// Ensure database schema & pgvector extension exist and seed reference lab profiles
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TerraMindDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHashingService>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();

    try
    {
        if (PgVectorStoreHelper.IsPostgres(db))
        {
            try
            {
                await db.Database.MigrateAsync();
            }
            catch (Exception migEx)
            {
                logger.LogWarning(migEx, "EF Core MigrateAsync could not run (e.g. Neon PgBouncer pooler); falling back to EnsureCreatedAsync.");
                await db.Database.EnsureCreatedAsync();
            }
        }
        else
        {
            await db.Database.EnsureCreatedAsync();
        }
        await PgVectorStoreHelper.EnsurePgVectorSchemaAsync(db, logger);
        await DbSeeder.SeedAsync(db, hasher, logger);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Database initialization skipped or failed; check PostgreSQL connection string.");
    }
}

// Trust reverse-proxy headers (Render, Google Cloud Run, Nginx, Cloudflare) so HTTPS, OAuth callbacks & client IPs resolve accurately
var forwardedOptions = new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost,
    ForwardLimit = null
};
forwardedOptions.KnownIPNetworks.Clear();
forwardedOptions.KnownProxies.Clear();
app.UseForwardedHeaders(forwardedOptions);

app.UseMiddleware<ObservabilityMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseResponseCompression();

// Skip in-container HTTPS redirection when behind Render / Cloud Run TLS-terminating edge proxy ($PORT set)
var behindTlsProxy = !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PORT"));
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.UseHsts();
    if (!behindTlsProxy)
    {
        app.UseHttpsRedirection();
    }
}
else if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        var path = ctx.Context.Request.Path.Value ?? "";
        if (path.StartsWith("/assets/", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable";
        }
        else if (path.EndsWith("index.html", StringComparison.OrdinalIgnoreCase) || path.EndsWith("sw.js", StringComparison.OrdinalIgnoreCase))
        {
            ctx.Context.Response.Headers.CacheControl = "no-cache,no-store,must-revalidate";
        }
        else
        {
            ctx.Context.Response.Headers.CacheControl = "public,max-age=86400";
        }
    }
});
app.MapStaticAssets();

app.UseCors("TerraMindStrictCors");
app.UseRateLimiter();
app.UseOutputCache();
app.UseAuthentication();
app.UseAuthorization();

var deployedGitCommit = ResolveDeployedGitCommit();
var releaseTag = Environment.GetEnvironmentVariable("TERRAMIND_RELEASE_TAG") ?? "v4.0.0-production-intelligence";

app.MapGet("/healthz", (TelemetryMetricsStore metrics) => Results.Ok(new
{
    status = "ok",
    service = "TerraMind.Server",
    release_tag = releaseTag,
    git_commit = deployedGitCommit,
    rule_engine_version = ScientificAgronomyEngine.RuleEngineVersion,
    crop_kb_version = EcoCropSqiEngine.CropKbVersion,
    crop_count = 45,
    telemetry = metrics.GetSnapshot(),
    utc = DateTime.UtcNow
})).AllowAnonymous();

app.MapGet("/api/system/version", (TelemetryMetricsStore metrics) => Results.Ok(new
{
    service = "TerraMind.Server",
    release_tag = releaseTag,
    git_commit = deployedGitCommit,
    rule_engine_version = ScientificAgronomyEngine.RuleEngineVersion,
    crop_kb_version = EcoCropSqiEngine.CropKbVersion,
    crop_count = 45,
    price_table_version = ScientificAgronomyEngine.PriceTableVersion,
    governance_version = "TM-GOV-3.3.0",
    uncertainty_disclosure = "Deterministic rule certainty (input completeness & USDA/FAO physics checks) is tracked separately from statistical model confidence (empirical Brier/ECE calibration on unseen external datasets).",
    live_telemetry = metrics.GetSnapshot(),
    utc = DateTime.UtcNow
})).AllowAnonymous();

app.MapGet("/metrics", (TelemetryMetricsStore metrics) =>
    Results.Text(metrics.RenderPrometheusText(), "text/plain; version=0.0.4")).AllowAnonymous();

app.MapControllers();
app.MapFallbackToFile("/index.html");

app.Run();

static string ResolveDeployedGitCommit()
{
    foreach (var envName in new[] { "RENDER_GIT_COMMIT", "TERRAMIND_BUILD_COMMIT", "GIT_COMMIT", "SOURCE_VERSION" })
    {
        var v = Environment.GetEnvironmentVariable(envName)?.Trim();
        if (!string.IsNullOrWhiteSpace(v) && !v.Equals("unknown", StringComparison.OrdinalIgnoreCase))
            return v.Length > 12 ? v[..12] : v;
    }
    try
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        for (int i = 0; i < 4 && dir is not null; i++, dir = dir.Parent)
        {
            var headPath = Path.Combine(dir.FullName, ".git", "HEAD");
            if (!File.Exists(headPath)) continue;
            var head = File.ReadAllText(headPath).Trim();
            if (head.StartsWith("ref:", StringComparison.OrdinalIgnoreCase))
            {
                var refPath = Path.Combine(dir.FullName, ".git", head[4..].Trim().Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(refPath))
                {
                    var sha = File.ReadAllText(refPath).Trim();
                    return sha.Length > 12 ? sha[..12] : sha;
                }
            }
            return head.Length > 12 ? head[..12] : head;
        }
    }
    catch { /* read-only fallback */ }
    return "unknown";
}

static string NormalizePostgresConnectionString(string raw)
{
    if (!raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
        && !raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        return raw;

    var uri = new Uri(raw);
    var userInfo = uri.UserInfo.Split(':', 2);
    var csb = new NpgsqlConnectionStringBuilder
    {
        Host = uri.Host,
        Port = uri.Port > 0 ? uri.Port : 5432,
        Database = uri.AbsolutePath.TrimStart('/'),
        Username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : string.Empty,
        Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty,
        SslMode = SslMode.Require,
        ChannelBinding = ChannelBinding.Prefer,
        Timeout = 30,
        KeepAlive = 30,
        MaxAutoPrepare = 0
    };
    return csb.ConnectionString;
}

public partial class Program;
