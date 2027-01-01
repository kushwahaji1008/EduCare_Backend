namespace EduCare.Modules.Identity.Models;

public sealed record RequestRegistrationOtpRequest(string OwnerEmail, string? Slug = null);

public sealed record RegisterTenantRequest(
    string InstitutionName,
    string Slug,
    int InstitutionType,
    string PrimaryBranchName,
    string TimezoneId,
    string Currency,
    string? PlanCode,
    string OwnerFullName,
    string OwnerEmail,
    string OwnerPassword,
    string? OwnerPhone,
    string EmailOtp = "");

public sealed record LoginRequest(string Email, string Password, string? DeviceLabel);

public sealed record MfaVerifyLoginRequest(string Code, string? DeviceLabel);

public sealed record SwitchContextRequest(Guid? TenantId, Guid? BranchId, bool PlatformMode = false);

public sealed record StepUpRequest(string Password, string? TotpCode);

public sealed record VerifyEmailRequest(string Token);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Token, string NewPassword);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record ConfirmTotpRequest(string Code);

public sealed record DisableTotpRequest(string Password, string TotpCode);

public sealed record AcceptInvitationRequest(string Token, string FullName, string? Password);
