using System.Security.Cryptography;
using System.Text;
namespace TerraMind.Server.Infrastructure.Security;
public interface IAtRestEncryptionService
{
    string? Encrypt(string? plaintext);
    string? Decrypt(string? ciphertext);
}
public sealed class AesGcmEncryptionService : IAtRestEncryptionService
{
    private const string Prefix = "v1:";
    private const int NonceSize = 12;
    private const int TagSize = 16;
    private readonly byte[] _key;

    public AesGcmEncryptionService(IConfiguration configuration)
    {
        var configuredKey = configuration["Security:EncryptionKey"]
            ?? Environment.GetEnvironmentVariable("TERRAMIND_ENCRYPTION_KEY")
            ?? "TerraMind-Dev-AtRest-AES256-GCM-Key-Replace-In-Production-2026!";
        _key = DeriveKey256(configuredKey);
    }
    public AesGcmEncryptionService(string rawSecret)
    {
        if (string.IsNullOrWhiteSpace(rawSecret))
            throw new ArgumentException("Encryption key cannot be empty.", nameof(rawSecret));
        _key = DeriveKey256(rawSecret);
    }
    private static byte[] DeriveKey256(string secret)
    {
        try
        {
            var decoded = Convert.FromBase64String(secret);
            if (decoded.Length == 32)
                return decoded;
        }
        catch (FormatException)
        {
            // Fall through to deterministic SHA-256 derivation
        }

        return SHA256.HashData(Encoding.UTF8.GetBytes(secret));
    }
    public string? Encrypt(string? plaintext)
    {
        if (plaintext is null)
            return null;
        if (plaintext.Length == 0)
            return string.Empty;

        var plainBytes = Encoding.UTF8.GetBytes(plaintext);
        var nonce = new byte[NonceSize];
        RandomNumberGenerator.Fill(nonce);

        var cipherBytes = new byte[plainBytes.Length];
        var tag = new byte[TagSize];

        using var aesGcm = new AesGcm(_key, TagSize);
        aesGcm.Encrypt(nonce, plainBytes, cipherBytes, tag);

        var combined = new byte[NonceSize + TagSize + cipherBytes.Length];
        Buffer.BlockCopy(nonce, 0, combined, 0, NonceSize);
        Buffer.BlockCopy(tag, 0, combined, NonceSize, TagSize);
        Buffer.BlockCopy(cipherBytes, 0, combined, NonceSize + TagSize, cipherBytes.Length);

        return Prefix + Convert.ToBase64String(combined);
    }

    public string? Decrypt(string? ciphertext)
    {
        if (ciphertext is null)
            return null;
        if (ciphertext.Length == 0)
            return string.Empty;

        if (!ciphertext.StartsWith(Prefix, StringComparison.Ordinal))
            throw new CryptographicException("Invalid encrypted payload version prefix.");

        var payload = Convert.FromBase64String(ciphertext[Prefix.Length..]);
        if (payload.Length < NonceSize + TagSize)
            throw new CryptographicException("Encrypted payload is truncated or corrupted.");

        var nonce = payload.AsSpan(0, NonceSize);
        var tag = payload.AsSpan(NonceSize, TagSize);
        var cipherBytes = payload.AsSpan(NonceSize + TagSize);
        var plainBytes = new byte[cipherBytes.Length];

        using var aesGcm = new AesGcm(_key, TagSize);
        aesGcm.Decrypt(nonce, cipherBytes, tag, plainBytes);

        return Encoding.UTF8.GetString(plainBytes);
    }
}
