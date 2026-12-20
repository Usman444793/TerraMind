using System.Net;
using System.Text.RegularExpressions;
namespace TerraMind.Server.Infrastructure.Security;
public static partial class InputSanitizer
{
    [GeneratedRegex(@"<\s*script[^>]*>.*?<\s*/\s*script\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex ScriptBlockRegex();

    [GeneratedRegex(@"<\s*style[^>]*>.*?<\s*/\s*style\s*>", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex StyleBlockRegex();

    [GeneratedRegex(@"<[^>]+>", RegexOptions.Singleline)]
    private static partial Regex HtmlTagRegex();

    [GeneratedRegex(@"(javascript\s*:|vbscript\s*:|data\s*:\s*text/html|on\w+\s*=)", RegexOptions.IgnoreCase)]
    private static partial Regex DangerousProtocolOrHandlerRegex();

    [GeneratedRegex(@"(\b(union\s+all\s+select|union\s+select|drop\s+table|delete\s+from|insert\s+into|xp_cmdshell|exec\s*\()\b|--\s*$|;\s*drop\b|'\s*or\s*'1'\s*=\s*'1)", RegexOptions.IgnoreCase)]
    private static partial Regex SqlInjectionSignatureRegex();

    public static string SanitizePlainText(string? input, int maxLength = 500)
    {
        if (string.IsNullOrWhiteSpace(input))
            return string.Empty;

        var decoded = WebUtility.HtmlDecode(input);
        var clean = ScriptBlockRegex().Replace(decoded, string.Empty);
        clean = StyleBlockRegex().Replace(clean, string.Empty);
        clean = HtmlTagRegex().Replace(clean, string.Empty);
        clean = DangerousProtocolOrHandlerRegex().Replace(clean, string.Empty);
        clean = clean.Replace("\0", string.Empty).Trim();

        return clean.Length > maxLength ? clean[..maxLength] : clean;
    }

    public static bool ContainsXssPayload(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return false;
        return ScriptBlockRegex().IsMatch(input)
            || DangerousProtocolOrHandlerRegex().IsMatch(input)
            || input.Contains("<iframe", StringComparison.OrdinalIgnoreCase)
            || input.Contains("<svg", StringComparison.OrdinalIgnoreCase)
            || input.Contains("<img", StringComparison.OrdinalIgnoreCase);
    }

    public static bool ContainsSqlInjectionSignature(string? input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return false;
        return SqlInjectionSignatureRegex().IsMatch(input);
    }
}
