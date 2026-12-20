using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using TerraMind.Server.Domain.Entities;

namespace TerraMind.Server.Infrastructure.Reporting;

/// <summary>
/// Computes deterministic SHA-256 tamper-evident verification checksums for TerraMind laboratory PDF reports
/// and renders a crisp vector verification matrix SVG for QuestPDF embedding.
/// </summary>
public static class ReportVerificationHelper
{
    public static string ComputeChecksum(SoilSample sample)
    {
        var canonical = string.Join("|",
            sample.SampleCode,
            sample.Region ?? "",
            sample.Nitrogen.ToString("F1", CultureInfo.InvariantCulture),
            sample.Phosphorus.ToString("F1", CultureInfo.InvariantCulture),
            sample.Potassium.ToString("F1", CultureInfo.InvariantCulture),
            sample.Ph.ToString("F2", CultureInfo.InvariantCulture),
            sample.Ec.ToString("F2", CultureInfo.InvariantCulture),
            sample.FertilityClass,
            sample.TopRecommendedCrop,
            sample.SoilHealthScore.ToString("F1", CultureInfo.InvariantCulture));

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(hash)[..16];
    }

    /// <summary>
    /// Renders a deterministic 21x21 high-contrast vector verification stamp SVG derived from the sample checksum
    /// for QuestPDF reports (with finder patterns in 3 corners + encoded SHA-256 bit payload).
    /// </summary>
    public static string BuildVerificationMatrixSvg(string checksumHex)
    {
        const int size = 21;
        var grid = new bool[size, size];
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"TERRAMIND-VERIFY:{checksumHex}"));

        void DrawFinder(int ox, int oy)
        {
            for (int y = 0; y < 7; y++)
            for (int x = 0; x < 7; x++)
            {
                bool border = x == 0 || x == 6 || y == 0 || y == 6;
                bool center = x >= 2 && x <= 4 && y >= 2 && y <= 4;
                grid[oy + y, ox + x] = border || center;
            }
        }

        DrawFinder(0, 0);
        DrawFinder(size - 7, 0);
        DrawFinder(0, size - 7);

        int bitIdx = 0;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inFinder = (x < 8 && y < 8) || (x >= size - 8 && y < 8) || (x < 8 && y >= size - 8);
                if (inFinder) continue;
                var b = bytes[(bitIdx / 8) % bytes.Length];
                grid[y, x] = ((b >> (bitIdx % 8)) & 1) == 1;
                bitIdx++;
            }
        }

        var sb = new StringBuilder();
        sb.Append("""<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 23 23" width="64" height="64">""");
        sb.Append("""<rect width="23" height="23" fill="#FFFFFF"/>""");
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                if (grid[y, x])
                    sb.Append($"""<rect x="{x + 1}" y="{y + 1}" width="1" height="1" fill="#080808"/>""");
            }
        }
        sb.Append("</svg>");
        return sb.ToString();
    }
}
