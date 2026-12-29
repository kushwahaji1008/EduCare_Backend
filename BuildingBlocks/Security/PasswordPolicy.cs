using System.Security.Cryptography;

namespace EduCore.BuildingBlocks.Security;

/// <summary>
/// Central password strength and temporary password generation rules (SEC-IAM-005):
/// - User-chosen passwords: minimum 8 characters containing uppercase, lowercase, digit, and special character.
/// - Admin-issued temporary passwords: 16-character CSPRNG mixed password (no ambiguous chars).
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;

    private const string Upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
    private const string Lower = "abcdefghijkmnopqrstuvwxyz";
    private const string Digits = "23456789";
    private const string Specials = "!@#$%^&*-_=+?";
    private const string AllChars = Upper + Lower + Digits + Specials;

    public static (bool IsValid, string ErrorMessage) Validate(string? password)
    {
        if (string.IsNullOrEmpty(password) || password.Length < MinLength)
        {
            return (false, $"Password must be at least {MinLength} characters and include uppercase, lowercase, a digit, and a special character.");
        }

        bool hasUpper = false;
        bool hasLower = false;
        bool hasDigit = false;
        bool hasSpecial = false;

        foreach (char ch in password)
        {
            if (char.IsAsciiLetterUpper(ch))
            {
                hasUpper = true;
            }
            else if (char.IsAsciiLetterLower(ch))
            {
                hasLower = true;
            }
            else if (char.IsAsciiDigit(ch))
            {
                hasDigit = true;
            }
            else if (!char.IsWhiteSpace(ch))
            {
                hasSpecial = true;
            }
        }

        if (!hasUpper || !hasLower || !hasDigit || !hasSpecial)
        {
            return (false, $"Password must be at least {MinLength} characters and include uppercase, lowercase, a digit, and a special character.");
        }

        return (true, string.Empty);
    }

    public static string GenerateTemporaryPassword(int length = 16)
    {
        int actualLength = Math.Max(length, 12);
        char[] buffer = new char[actualLength];

        buffer[0] = Pick(Upper);
        buffer[1] = Pick(Lower);
        buffer[2] = Pick(Digits);
        buffer[3] = Pick(Specials);

        for (int i = 4; i < actualLength; i++)
        {
            buffer[i] = Pick(AllChars);
        }

        // Fisher-Yates shuffle using CSPRNG
        for (int i = actualLength - 1; i > 0; i--)
        {
            int j = RandomNumberGenerator.GetInt32(i + 1);
            (buffer[i], buffer[j]) = (buffer[j], buffer[i]);
        }

        return new string(buffer);
    }

    private static char Pick(string alphabet) => alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
}
