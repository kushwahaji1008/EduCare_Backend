using System.Security.Cryptography;
using System.Text;
using EduCare.BuildingBlocks.Application.Security;
using Microsoft.AspNetCore.DataProtection;

namespace EduCare.BuildingBlocks.Infrastructure.Security;

/// <summary>
/// OWASP-aligned PBKDF2-HMAC-SHA512 password hasher (210,000 iterations, 128-bit salt,
/// 256-bit derived key, constant-time comparison).
/// Format: pbkdf2-sha512$iterations$saltB64$hashB64
/// </summary>
public sealed class Pbkdf2PasswordHasher : IPasswordHasher
{
    private const string Algorithm = "pbkdf2-sha512";
    private const int SaltBytes = 16;
    private const int KeyBytes = 32;
    private const int Iterations = 210_000;

    public string HashPassword(string password)
    {
        ArgumentException.ThrowIfNullOrEmpty(password);

        byte[] salt = RandomNumberGenerator.GetBytes(SaltBytes);
        byte[] hash = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password),
            salt,
            Iterations,
            HashAlgorithmName.SHA512,
            KeyBytes);

        return $"{Algorithm}${Iterations}${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    public bool VerifyPassword(string password, string encodedHash)
    {
        if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(encodedHash))
        {
            return false;
        }

        string[] parts = encodedHash.Split('$');
        if (parts.Length != 4
            || !string.Equals(parts[0], Algorithm, StringComparison.Ordinal)
            || !int.TryParse(parts[1], out int iterations)
            || iterations < 10_000)
        {
            return false;
        }

        try
        {
            byte[] salt = Convert.FromBase64String(parts[2]);
            byte[] expected = Convert.FromBase64String(parts[3]);
            byte[] actual = Rfc2898DeriveBytes.Pbkdf2(
                Encoding.UTF8.GetBytes(password),
                salt,
                iterations,
                HashAlgorithmName.SHA512,
                expected.Length);

            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch (FormatException)
        {
            return false;
        }
    }
}

public sealed class CryptoTokenGenerator : ITokenGenerator
{
    public string GenerateOpaqueToken(int byteLength = 32)
    {
        if (byteLength < 16)
        {
            throw new ArgumentOutOfRangeException(nameof(byteLength), "Token entropy must be at least 16 bytes.");
        }

        byte[] bytes = RandomNumberGenerator.GetBytes(byteLength);
        return Convert.ToBase64String(bytes)
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    public string HashTokenSha256(string token) => HashValueSha256(token);

    public string HashValueSha256(string value)
    {
        ArgumentNullException.ThrowIfNull(value);
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexStringLower(hash);
    }
}

public sealed class DataProtectionSecretProtector(IDataProtectionProvider provider) : ISecretProtector
{
    private readonly IDataProtector _protector = provider.CreateProtector("EduCare.Identity.Secrets.v1");

    public string Protect(string plaintext) => _protector.Protect(plaintext);

    public string Unprotect(string ciphertext) => _protector.Unprotect(ciphertext);
}

/// <summary>
/// RFC 6238 TOTP implementation (HMAC-SHA1, 6 digits, 30-second window) with replay prevention
/// via lastUsedTimeStep tracking (FR-IAM-003, FR-IAM-004, SEC-IAM-001).
/// </summary>
public sealed class Rfc6238TotpService : ITotpService
{
    private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public string GenerateBase32Secret(int byteLength = 20)
    {
        byte[] key = RandomNumberGenerator.GetBytes(byteLength);
        return ToBase32(key);
    }

    public string BuildOtpAuthUri(string issuer, string accountLabel, string base32Secret)
    {
        string escapedIssuer = Uri.EscapeDataString(issuer);
        string escapedLabel = Uri.EscapeDataString($"{issuer}:{accountLabel}");
        return $"otpauth://totp/{escapedLabel}?secret={base32Secret}&issuer={escapedIssuer}&algorithm=SHA1&digits=6&period=30";
    }

    public string ComputeCode(string base32Secret, DateTimeOffset utcNow, int periodSeconds = 30, int digits = 6)
    {
        long timeStep = utcNow.ToUnixTimeSeconds() / periodSeconds;
        return ComputeCodeForStep(FromBase32(base32Secret), timeStep, digits);
    }

    public bool VerifyCode(
        string base32Secret,
        string code,
        DateTimeOffset utcNow,
        long? lastUsedTimeStep,
        out long matchedTimeStep)
    {
        matchedTimeStep = 0;
        string normalized = (code ?? string.Empty).Replace(" ", string.Empty, StringComparison.Ordinal).Trim();
        if (normalized.Length != 6 || !normalized.All(char.IsAsciiDigit))
        {
            return false;
        }

        byte[] secretBytes;
        try
        {
            secretBytes = FromBase32(base32Secret);
        }
        catch (FormatException)
        {
            return false;
        }

        long currentStep = utcNow.ToUnixTimeSeconds() / 30;
        byte[] providedBytes = Encoding.ASCII.GetBytes(normalized);

        for (long offset = -1; offset <= 1; offset++)
        {
            long candidateStep = currentStep + offset;
            if (lastUsedTimeStep.HasValue && candidateStep <= lastUsedTimeStep.Value)
            {
                continue;
            }

            string expected = ComputeCodeForStep(secretBytes, candidateStep, 6);
            if (CryptographicOperations.FixedTimeEquals(providedBytes, Encoding.ASCII.GetBytes(expected)))
            {
                matchedTimeStep = candidateStep;
                return true;
            }
        }

        return false;
    }

    private static string ComputeCodeForStep(byte[] secret, long timeStep, int digits)
    {
        Span<byte> counter = stackalloc byte[8];
        for (int i = 7; i >= 0; i--)
        {
            counter[i] = (byte)(timeStep & 0xFF);
            timeStep >>= 8;
        }

#pragma warning disable CA5350 // RFC 6238 TOTP (Google Authenticator / Authy) mandates HMAC-SHA1; HMAC-SHA1 remains secure for PRF use
        byte[] hash = HMACSHA1.HashData(secret, counter);
#pragma warning restore CA5350
        int offset = hash[^1] & 0x0F;
        int binaryCode = ((hash[offset] & 0x7F) << 24)
            | (hash[offset + 1] << 16)
            | (hash[offset + 2] << 8)
            | hash[offset + 3];

        int modulus = (int)Math.Pow(10, digits);
        int otp = binaryCode % modulus;
        return otp.ToString($"D{digits}", System.Globalization.CultureInfo.InvariantCulture);
    }

    private static string ToBase32(byte[] data)
    {
        var result = new StringBuilder((data.Length * 8 + 4) / 5);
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

            int index = 0x1F & (buffer >> (bitsLeft - 5));
            bitsLeft -= 5;
            result.Append(Base32Alphabet[index]);
        }

        return result.ToString();
    }

    private static byte[] FromBase32(string base32)
    {
        string cleaned = base32.Trim().TrimEnd('=').Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
        if (cleaned.Length == 0)
        {
            throw new FormatException("Base32 secret is empty.");
        }

        var output = new byte[cleaned.Length * 5 / 8];
        int buffer = 0;
        int bitsLeft = 0;
        int count = 0;

        foreach (char c in cleaned)
        {
            int val = Base32Alphabet.IndexOf(c, StringComparison.Ordinal);
            if (val < 0)
            {
                throw new FormatException($"Invalid Base32 character '{c}'.");
            }

            buffer <<= 5;
            buffer |= val & 31;
            bitsLeft += 5;

            if (bitsLeft >= 8)
            {
                output[count++] = (byte)((buffer >> (bitsLeft - 8)) & 0xFF);
                bitsLeft -= 8;
            }
        }

        return output;
    }
}
