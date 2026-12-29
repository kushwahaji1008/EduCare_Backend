namespace EduCore.BuildingBlocks.Application.Security;

public interface IPasswordHasher
{
    string HashPassword(string password);
    bool VerifyPassword(string password, string encodedHash);
}

public interface ITokenGenerator
{
    string GenerateOpaqueToken(int byteLength = 32);
    string HashTokenSha256(string token);
    string HashValueSha256(string value);
}

public interface ISecretProtector
{
    string Protect(string plaintext);
    string Unprotect(string ciphertext);
}

public interface ITotpService
{
    string GenerateBase32Secret(int byteLength = 20);
    string BuildOtpAuthUri(string issuer, string accountLabel, string base32Secret);
    string ComputeCode(string base32Secret, DateTimeOffset utcNow, int periodSeconds = 30, int digits = 6);
    bool VerifyCode(string base32Secret, string code, DateTimeOffset utcNow, long? lastUsedTimeStep, out long matchedTimeStep);
}
