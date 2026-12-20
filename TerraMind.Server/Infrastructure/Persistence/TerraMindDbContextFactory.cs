using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using TerraMind.Server.Infrastructure.Security;
namespace TerraMind.Server.Infrastructure.Persistence;
public sealed class TerraMindDbContextFactory : IDesignTimeDbContextFactory<TerraMindDbContext>
{
    public TerraMindDbContext CreateDbContext(string[] args)
    {
        var config = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("appsettings.Development.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        var connStr = config.GetConnectionString("DefaultConnection")
            ?? Environment.GetEnvironmentVariable("TERRAMIND_DB_CONNECTION")
            ?? "Host=localhost;Port=5432;Database=terramind;Username=postgres;Password=postgres";

        var optionsBuilder = new DbContextOptionsBuilder<TerraMindDbContext>();
        optionsBuilder.UseNpgsql(connStr);

        var encryption = new AesGcmEncryptionService(config);
        return new TerraMindDbContext(optionsBuilder.Options, encryption);
    }
}
