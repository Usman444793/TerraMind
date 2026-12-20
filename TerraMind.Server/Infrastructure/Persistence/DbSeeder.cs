using System.Globalization;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TerraMind.Server.Application.DTOs;
using TerraMind.Server.Domain.Entities;
using TerraMind.Server.Infrastructure.AI;
using TerraMind.Server.Infrastructure.Security;
namespace TerraMind.Server.Infrastructure.Persistence;
public static class DbSeeder
{
    public static async Task SeedAsync(
        TerraMindDbContext db,
        IPasswordHashingService passwordHasher,
        ILogger logger)
    {
        const string demoEmail = "agronomist@terramind.ai";
        var normalized = demoEmail.ToUpperInvariant();

        var user = await db.Users.FirstOrDefaultAsync(u => u.NormalizedEmail == normalized);
        if (user is null)
        {
            user = new ApplicationUser
            {
                FullName = "Dr. Amna Rehman (Lead Agronomist)",
                Email = demoEmail,
                NormalizedEmail = normalized,
                PasswordHash = passwordHasher.HashPassword("TerraMind@2026!"),
                Role = "Admin",
                Organization = "TerraMind Soil Fertility Lab — Group 7",
                AuthProvider = "Local",
                EncryptedContactPhone = "+92-300-5550199"
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded demo enterprise account: {Email}", demoEmail);
        }
        else if (user.Organization == "TerraMind Soil Fertility Lab — Group 6")
        {
            user.Organization = "TerraMind Soil Fertility Lab — Group 7";
            await db.SaveChangesAsync();
        }

        if (await db.SoilSamples.AnyAsync())
            return;

        var referenceSamples = new (string Code, string Region, string Plot, string Notes, AnalyzeSoilRequest Req)[]
        {
            (
                "TM-LAB-1001", "Punjab Indus Basin", "PLOT-IND-01A",
                "Irrigated alluvial plain prior to monsoon paddy sowing; canal water EC 0.45 dS/m.",
                new AnalyzeSoilRequest { Nitrogen = 92, Phosphorus = 48, Potassium = 42, Temperature = 24.5, Humidity = 82, Ph = 6.6, Rainfall = 228, Ec = 1.05, OrganicCarbon = 0.94, SoilTexture = "Clay", Season = "Kharif" }
            ),
            (
                "TM-LAB-1002", "Sindh Lower Delta", "PLOT-SND-08B",
                "Visible surface salt crust after dry winter fallow; urgent gypsum + leaching assessment requested.",
                new AnalyzeSoilRequest { Nitrogen = 48, Phosphorus = 26, Potassium = 28, Temperature = 31.2, Humidity = 56, Ph = 8.7, Rainfall = 64, Ec = 4.95, OrganicCarbon = 0.34, SoilTexture = "Clay", Season = "Kharif" }
            ),
            (
                "TM-LAB-1003", "Potohar Uplands", "PLOT-POT-14C",
                "Rainfed winter chickpea rotation plot; low organic carbon observed in 0-15 cm topsoil.",
                new AnalyzeSoilRequest { Nitrogen = 36, Phosphorus = 64, Potassium = 78, Temperature = 18.8, Humidity = 52, Ph = 7.1, Rainfall = 78, Ec = 1.18, OrganicCarbon = 0.62, SoilTexture = "Loamy", Season = "Rabi" }
            ),
            (
                "TM-LAB-1004", "Multan Cotton Belt", "PLOT-MLT-22D",
                "High-yield hybrid cotton trial block; balanced potassium with slight subsurface salinity.",
                new AnalyzeSoilRequest { Nitrogen = 118, Phosphorus = 46, Potassium = 24, Temperature = 27.4, Humidity = 74, Ph = 7.4, Rainfall = 84, Ec = 2.35, OrganicCarbon = 0.72, SoilTexture = "Clay", Season = "Kharif" }
            ),
            (
                "TM-LAB-1005", "Thal Sandy Loam", "PLOT-THL-05E",
                "Severely nitrogen-depleted sandy block requiring split fertigation and compost incorporation.",
                new AnalyzeSoilRequest { Nitrogen = 14, Phosphorus = 15, Potassium = 18, Temperature = 33.0, Humidity = 44, Ph = 7.5, Rainfall = 46, Ec = 1.65, OrganicCarbon = 0.28, SoilTexture = "Sandy", Season = "Zaid" }
            ),
            (
                "TM-LAB-1006", "Swat Temperate Valley", "PLOT-SWT-09F",
                "High-elevation orchard terrace rich in potassium and organic matter; ideal for temperate fruit.",
                new AnalyzeSoilRequest { Nitrogen = 28, Phosphorus = 132, Potassium = 198, Temperature = 21.5, Humidity = 91, Ph = 6.1, Rainfall = 114, Ec = 0.68, OrganicCarbon = 1.15, SoilTexture = "Loamy", Season = "Perennial" }
            )
        };

        foreach (var item in referenceSamples)
        {
            var pred = PythonAiClient.BuildFallbackPrediction(item.Req);
            var vecLiteral = "[" + string.Join(",", pred.Embedding128d.Select(v => v.ToString("G6", CultureInfo.InvariantCulture))) + "]";
            var entity = new SoilSample
            {
                UserId = user.Id,
                SampleCode = item.Code,
                Region = item.Region,
                Nitrogen = item.Req.Nitrogen,
                Phosphorus = item.Req.Phosphorus,
                Potassium = item.Req.Potassium,
                Temperature = item.Req.Temperature,
                Humidity = item.Req.Humidity,
                Ph = item.Req.Ph,
                Rainfall = item.Req.Rainfall,
                Ec = item.Req.Ec,
                OrganicCarbon = item.Req.OrganicCarbon,
                SoilTexture = item.Req.SoilTexture,
                Season = item.Req.Season,
                EncryptedFieldNotes = item.Notes,
                EncryptedPlotIdentifier = item.Plot,
                FertilityClass = pred.FertilityClass,
                FertilityConfidence = pred.FertilityConfidence,
                SoilHealthScore = pred.SoilHealthScore,
                TopRecommendedCrop = pred.TopCrops[0].Crop,
                TopCropConfidence = pred.TopCrops[0].Confidence,
                TopCropsJson = JsonSerializer.Serialize(pred.TopCrops),
                FertilityProbabilitiesJson = JsonSerializer.Serialize(pred.FertilityProbabilities),
                ShapCropJson = JsonSerializer.Serialize(pred.ShapCropAttributions),
                ShapFertilityJson = JsonSerializer.Serialize(pred.ShapFertilityAttributions),
                ModelMetadataJson = JsonSerializer.Serialize(pred.ModelMetadata),
                EmbeddingVectorLiteral = vecLiteral,
                CreatedAtUtc = DateTime.UtcNow.AddHours(-Random.Shared.Next(2, 96))
            };
            db.SoilSamples.Add(entity);
        }
        await db.SaveChangesAsync();
        await PgVectorStoreHelper.SyncAllMissingVectorsAsync(db);
        logger.LogInformation("Seeded {Count} reference soil samples with 128D pgvector embeddings.", referenceSamples.Length);
    }
}
