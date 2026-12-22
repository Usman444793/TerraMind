using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Npgsql;
namespace TerraMind.Server.Infrastructure.Persistence;
public sealed record SimilarSoilMatch(
    Guid Id,
    string SampleCode,
    string? Region,
    string FertilityClass,
    double SoilHealthScore,
    string TopRecommendedCrop,
    double Ph,
    double Ec,
    string SoilTexture,
    string Season,
    double Similarity);
public static class PgVectorStoreHelper
{
    public static bool IsPgVectorExtensionActive { get; private set; }
    public static bool IsPostgres(TerraMindDbContext db) =>
        db.Database.ProviderName?.Contains("Npgsql", StringComparison.OrdinalIgnoreCase) == true;
    public static string ToVectorLiteral(float[] embedding) =>
        "[" + string.Join(",", embedding.Select(v => v.ToString("G6", CultureInfo.InvariantCulture))) + "]";
    public static float[] ParseVectorLiteral(string? literal)
    {
        if (string.IsNullOrWhiteSpace(literal)) return [];
        try
        {
            return JsonSerializer.Deserialize<float[]>(literal) ?? [];
        }
        catch
        {
            return [];
        }
    }
    public static async Task EnsurePgVectorSchemaAsync(
        TerraMindDbContext db,
        ILogger? logger = null,
        CancellationToken ct = default)
    {
        if (!IsPostgres(db))
        {
            IsPgVectorExtensionActive = false;
            return;
        }
        string[] alterStatements =
        [
            """ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "EncryptedTotpSecret" text;""",
            """ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "EncryptedMfaRecoveryCodesJson" text;""",
            """ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "MicrosoftSubjectId" text;""",
            """ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "PasswordResetTokenHash" text;""",
            """ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "PasswordResetExpiresUtc" timestamp with time zone;""",
            """ALTER TABLE "Users" ADD COLUMN IF NOT EXISTS "TwoFactorEnabled" boolean NOT NULL DEFAULT false;""",
            """ALTER TABLE "AdvisoryReports" ADD COLUMN IF NOT EXISTS "Language" text NOT NULL DEFAULT 'en';""",
            """ALTER TABLE "AdvisoryReports" ADD COLUMN IF NOT EXISTS "VoiceSummaryText" text;""",
            """ALTER TABLE "AdvisoryReports" ADD COLUMN IF NOT EXISTS "EconomicRoiJson" text NOT NULL DEFAULT '{}';""",
            """ALTER TABLE "SoilSamples" ADD COLUMN IF NOT EXISTS "EnvironmentalTelemetryJson" text;""",
            """ALTER TABLE "RecommendationFeedbacks" ADD COLUMN IF NOT EXISTS "PredictedYieldTHa" double precision;""",
            """ALTER TABLE "RecommendationFeedbacks" ADD COLUMN IF NOT EXISTS "PostSeasonPh" double precision;""",
            """ALTER TABLE "RecommendationFeedbacks" ADD COLUMN IF NOT EXISTS "PostSeasonEc" double precision;""",
            """ALTER TABLE "RecommendationFeedbacks" ADD COLUMN IF NOT EXISTS "PostSeasonEspPct" double precision;""",
            """ALTER TABLE "RecommendationFeedbacks" ADD COLUMN IF NOT EXISTS "AgronomistVerdict" text NOT NULL DEFAULT 'Pending';"""
        ];

        foreach (var sql in alterStatements)
        {
            await db.Database.ExecuteSqlRawAsync(sql, ct);
        }

        try
        {
            await db.Database.ExecuteSqlRawAsync("CREATE EXTENSION IF NOT EXISTS vector;", ct);
            await db.Database.ExecuteSqlRawAsync(
                """ALTER TABLE "SoilSamples" ADD COLUMN IF NOT EXISTS "EmbeddingVec" vector(128);""", ct);
            await db.Database.ExecuteSqlRawAsync(
                """CREATE INDEX IF NOT EXISTS "IX_SoilSamples_EmbeddingVec_HNSW" ON "SoilSamples" USING hnsw ("EmbeddingVec" vector_cosine_ops);""", ct);
            IsPgVectorExtensionActive = true;
            logger?.LogInformation("PostgreSQL pgvector extension and HNSW vector(128) cosine index are ACTIVE.");
        }
        catch (PostgresException ex) when (ex.SqlState is "0A000" or "58P01" or "42704")
        {
            IsPgVectorExtensionActive = false;
            logger?.LogWarning(
                "PostgreSQL 'vector' (pgvector) extension is not installed on this local server ({SqlState}). " +
                "Continuing seamlessly with PostgreSQL-backed 128D cosine vector search. Use docker-compose.yml (pgvector/pgvector:pg17) or install pgvector for native HNSW indexing.",
                ex.SqlState);
        }
    }
    public static async Task UpsertVectorAsync(TerraMindDbContext db, Guid sampleId, string? vectorLiteral, CancellationToken ct = default)
    {
        if (!IsPostgres(db) || !IsPgVectorExtensionActive || string.IsNullOrWhiteSpace(vectorLiteral)) return;

        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""UPDATE "SoilSamples" SET "EmbeddingVec" = CAST({vectorLiteral} AS vector) WHERE "Id" = {sampleId};""",
            ct);
    }
    public static async Task SyncAllMissingVectorsAsync(TerraMindDbContext db, CancellationToken ct = default)
    {
        if (!IsPostgres(db) || !IsPgVectorExtensionActive) return;

        await db.Database.ExecuteSqlRawAsync(
            """
            UPDATE "SoilSamples"
            SET "EmbeddingVec" = CAST("EmbeddingVectorLiteral" AS vector)
            WHERE "EmbeddingVec" IS NULL AND "EmbeddingVectorLiteral" IS NOT NULL;
            """,
            ct);
    }
    public static async Task<(string Engine, List<SimilarSoilMatch> Matches)> SearchSimilarAsync(
        TerraMindDbContext db,
        Guid userId,
        string targetVectorLiteral,
        Guid? excludeId,
        int topK,
        CancellationToken ct = default)
    {
        if (IsPostgres(db) && IsPgVectorExtensionActive)
        {
            var matches = new List<SimilarSoilMatch>();
            var conn = (NpgsqlConnection)db.Database.GetDbConnection();
            var shouldClose = conn.State != System.Data.ConnectionState.Open;
            if (shouldClose) await conn.OpenAsync(ct);
            try
            {
                await using var cmd = conn.CreateCommand();
                cmd.CommandText =
                    """
                    SELECT "Id", "SampleCode", "Region", "FertilityClass", "SoilHealthScore",
                           "TopRecommendedCrop", "Ph", "Ec", "SoilTexture", "Season",
                           ROUND((1.0 - ("EmbeddingVec" <=> CAST(@vec AS vector)))::numeric, 4)::double precision AS similarity
                    FROM "SoilSamples"
                    WHERE "UserId" = @userId
                      AND "EmbeddingVec" IS NOT NULL
                      AND (@excludeId IS NULL OR "Id" <> @excludeId)
                    ORDER BY "EmbeddingVec" <=> CAST(@vec AS vector)
                    LIMIT @topK;
                    """;
                cmd.Parameters.AddWithValue("@userId", userId);
                cmd.Parameters.AddWithValue("@vec", targetVectorLiteral);
                cmd.Parameters.AddWithValue("@excludeId", excludeId.HasValue ? excludeId.Value : DBNull.Value);
                cmd.Parameters.AddWithValue("@topK", topK);
                await using var reader = await cmd.ExecuteReaderAsync(ct);
                while (await reader.ReadAsync(ct))
                {
                    matches.Add(new SimilarSoilMatch(
                        reader.GetGuid(0),
                        reader.GetString(1),
                        reader.IsDBNull(2) ? null : reader.GetString(2),
                        reader.GetString(3),
                        reader.GetDouble(4),
                        reader.GetString(5),
                        reader.GetDouble(6),
                        reader.GetDouble(7),
                        reader.GetString(8),
                        reader.GetString(9),
                        reader.GetDouble(10)));
                }
            }
            finally
            {
                if (shouldClose) await conn.CloseAsync();
            }
            return ("pgvector-hnsw-cosine", matches);
        }
        var targetVec = ParseVectorLiteral(targetVectorLiteral);
        var query = db.SoilSamples.AsNoTracking()
            .Where(s => s.UserId == userId && s.EmbeddingVectorLiteral != null);
        if (excludeId.HasValue)
            query = query.Where(s => s.Id != excludeId.Value);
        var rows = await query.ToListAsync(ct);
        var fallbackMatches = rows
            .Select(s => new SimilarSoilMatch(
                s.Id,
                s.SampleCode,
                s.Region,
                s.FertilityClass,
                s.SoilHealthScore,
                s.TopRecommendedCrop,
                s.Ph,
                s.Ec,
                s.SoilTexture,
                s.Season,
                Math.Round(CosineSimilarity(targetVec, ParseVectorLiteral(s.EmbeddingVectorLiteral)), 4)))
            .OrderByDescending(m => m.Similarity)
            .Take(topK)
            .ToList();
        var engineName = IsPostgres(db) ? "postgresql-cosine-128d" : "cosine-vector-index";
        return (engineName, fallbackMatches);
    }
    public static double CosineSimilarity(float[] a, float[] b)
    {
        if (a.Length == 0 || a.Length != b.Length) return 0;
        double dot = 0, normA = 0, normB = 0;
        for (int i = 0; i < a.Length; i++)
        {
            dot += a[i] * b[i];
            normA += a[i] * a[i];
            normB += b[i] * b[i];
        }
        var denom = Math.Sqrt(normA) * Math.Sqrt(normB);
        return denom > 1e-8 ? dot / denom : 0;
    }
}
