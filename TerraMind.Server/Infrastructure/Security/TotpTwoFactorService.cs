using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace TerraMind.Server.Infrastructure.Security;

public interface ITotpTwoFactorService
{
    string GenerateBase32Secret(int byteLength = 20);
    string BuildOtpAuthUri(string email, string base32Secret, string issuer = "TerraMind");
    string ComputeCode(string base32Secret, DateTimeOffset? timestamp = null);
    bool VerifyCode(string base32Secret, string code, DateTimeOffset? timestamp = null, int allowedDriftSteps = 2);
}
public sealed class TotpTwoFactorService : ITotpTwoFactorService
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
    private const int StepSeconds = 30;
    private const int Digits = 6;
    public string GenerateBase32Secret(int byteLength = 20)
    {
        var bytes = RandomNumberGenerator.GetBytes(byteLength);
        return ToBase32(bytes);
    }
    public string BuildOtpAuthUri(string email, string base32Secret, string issuer = "TerraMind")
    {
        var encIssuer = Uri.EscapeDataString(issuer);
        var encLabel = Uri.EscapeDataString($"{issuer}:{email}");
        return $"otpauth://totp/{encLabel}?secret={base32Secret}&issuer={encIssuer}&algorithm=SHA1&digits={Digits}&period={StepSeconds}";
    }
    public string ComputeCode(string base32Secret, DateTimeOffset? timestamp = null)
    {
        var secretBytes = FromBase32(base32Secret);
        var unixSeconds = (timestamp ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        var counter = unixSeconds / StepSeconds;
        return ComputeHotp(secretBytes, counter);
    }

    public bool VerifyCode(string base32Secret, string code, DateTimeOffset? timestamp = null, int allowedDriftSteps = 2)
    {
        if (string.IsNullOrWhiteSpace(base32Secret) || string.IsNullOrWhiteSpace(code))
            return false;

        var cleanCode = code.Replace(" ", "").Replace("-", "").Trim();
        if (cleanCode.Length != Digits || !cleanCode.All(char.IsDigit))
            return false;

        byte[] secretBytes;
        try
        {
            secretBytes = FromBase32(base32Secret);
        }
        catch
        {
            return false;
        }

        var unixSeconds = (timestamp ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds();
        var baseCounter = unixSeconds / StepSeconds;
        var inputBytes = Encoding.ASCII.GetBytes(cleanCode);

        for (int offset = -allowedDriftSteps; offset <= allowedDriftSteps; offset++)
        {
            var expected = ComputeHotp(secretBytes, baseCounter + offset);
            if (CryptographicOperations.FixedTimeEquals(inputBytes, Encoding.ASCII.GetBytes(expected)))
                return true;
        }

        return false;
    }

    private static string ComputeHotp(byte[] secret, long counter)
    {
        Span<byte> counterBytes = stackalloc byte[8];
        BinaryPrimitives.WriteInt64BigEndian(counterBytes, counter);

        using var hmac = new HMACSHA1(secret);
        var hash = hmac.ComputeHash(counterBytes.ToArray());
        var offset = hash[^1] & 0x0F;

        var binaryCode =
            ((hash[offset] & 0x7F) << 24)
            | ((hash[offset + 1] & 0xFF) << 16)
            | ((hash[offset + 2] & 0xFF) << 8)
            | (hash[offset + 3] & 0xFF);

        var otp = binaryCode % 1_000_000;
        return otp.ToString("D6");
    }

    private static string ToBase32(byte[] data)
    {
        var sb = new StringBuilder((data.Length * 8 + 4) / 5);
        int buffer = data[0];
        int next = 1;
        int bitsLeft = 8;

        while (bitsLeft > 0 || next < data.Length)
        {
            if (bitsLeft < 5)
            {
                if (next < data.Length)
                {
                    buffer <<= 8;
                    buffer |= data[next++] & 0xFF;
                    bitsLeft += 8;
                }
                else
                {
                    int pad = 5 - bitsLeft;
                    buffer <<= pad;
                    bitsLeft += pad;
                }
            }

            int index = (buffer >> (bitsLeft - 5)) & 0x1F;
            bitsLeft -= 5;
            sb.Append(Base32Alphabet[index]);
        }

        return sb.ToString();
    }

    private static byte[] FromBase32(string base32)
    {
        var clean = base32.Trim().TrimEnd('=').ToUpperInvariant();
        var output = new List<byte>(clean.Length * 5 / 8);
        int buffer = 0;
        int bitsLeft = 0;

        foreach (var ch in clean)
        {
            var val = Base32Alphabet.IndexOf(ch);
            if (val < 0)
                throw new FormatException($"Invalid Base32 character '{ch}'.");

            buffer = (buffer << 5) | val;
            bitsLeft += 5;

            if (bitsLeft >= 8)
            {
                bitsLeft -= 8;
                output.Add((byte)((buffer >> bitsLeft) & 0xFF));
            }
        }

        return output.ToArray();
    }
}
