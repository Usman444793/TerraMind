using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using TerraMind.Server.Infrastructure.AI;
using TerraMind.Server.Infrastructure.Persistence;
namespace TerraMind.Server.Controllers;
[ApiController]
[Route("api/v1/models")]
public sealed class ModelsController(
    IPythonAiClient aiClient,
    TerraMindDbContext db) : ControllerBase
{
    [HttpGet("benchmarks")]
    [AllowAnonymous]
    [OutputCache(PolicyName = "public-fast-5m")]
    public async Task<IActionResult> GetBenchmarks(CancellationToken ct)
    {
        var benchmarks = await aiClient.GetBenchmarksAsync(ct);
        return Ok(benchmarks);
    }

    [HttpGet("governance")]
    [AllowAnonymous]
    [OutputCache(PolicyName = "public-fast-5m")]
    public async Task<IActionResult> GetGovernance(CancellationToken ct)
    {
        var governance = await aiClient.GetGovernanceAsync(ct);
        return Ok(governance);
    }
    [HttpGet("mcp-tools")]
    [AllowAnonymous]
    [OutputCache(PolicyName = "public-fast-5m")]
    public async Task<IActionResult> GetMcpTools(CancellationToken ct)
    {
        var tools = await aiClient.GetMcpToolsAsync(ct);
        return Ok(tools);
    }
    [HttpGet("drift")]
    [Authorize]
    public async Task<IActionResult> GetDataDrift(CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub")!);
        var recent = await db.SoilSamples.AsNoTracking()
            .Where(s => s.UserId == userId)
            .OrderByDescending(s => s.CreatedAtUtc)
            .Take(250)
            .Select(s => new
            {
                nitrogen = s.Nitrogen,
                phosphorus = s.Phosphorus,
                potassium = s.Potassium,
                ph = s.Ph,
                ec = s.Ec,
                organic_carbon = s.OrganicCarbon,
                temperature = s.Temperature,
                rainfall = s.Rainfall
            })
            .ToListAsync(ct);
        var drift = await aiClient.EvaluateDriftAsync(recent, ct);
        return Ok(drift);
    }
    [HttpGet("health")]
    [AllowAnonymous]
    public async Task<IActionResult> GetSystemHealth(CancellationToken ct)
    {
        var aiHealth = await aiClient.GetHealthAsync(ct);
        var rawUid = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        var sampleCount = Guid.TryParse(rawUid, out var uid)
            ? await db.SoilSamples.AsNoTracking().CountAsync(s => s.UserId == uid, ct)
            : 0;
        var isPostgres = db.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true;

        return Ok(new
        {
            status = "operational",
            serverUtc = DateTime.UtcNow,
            database = new
            {
                provider = isPostgres
                    ? (PgVectorStoreHelper.IsPgVectorExtensionActive ? "PostgreSQL + pgvector (HNSW)" : "PostgreSQL (128D Cosine Mode)")
                    : "InMemory Test Store",
                pgvectorEnabled = isPostgres && PgVectorStoreHelper.IsPgVectorExtensionActive,
                totalSoilSamples = sampleCount
            },
            aiMicroservice = aiHealth
        });
    }
}
