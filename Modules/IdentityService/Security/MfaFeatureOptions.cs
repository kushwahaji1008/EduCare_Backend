namespace EduCare.Modules.Identity.Security;

/// <summary>
/// Runtime feature toggle controlling whether TOTP MFA / 2FA enrollment,
/// login challenges, and step-up TOTP verification are enforced.
/// Defaults to true in code; set Mfa:Enabled=false (env Mfa__Enabled=false)
/// to pause MFA cleanly without deleting policies, secrets, or schema.
/// </summary>
public sealed class MfaFeatureOptions
{
    public bool Enabled { get; init; } = true;
}
