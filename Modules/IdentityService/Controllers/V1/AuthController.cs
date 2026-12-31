using EduCare.BuildingBlocks.Application.Security;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Identity.Models;
using EduCare.Modules.Identity.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Hosting;

namespace EduCare.Modules.Identity.Controllers.V1;

[ApiController]
[Route("")]
public sealed class AuthController(
    [FromServices] AuthAppService service,
    [FromServices] IHostEnvironment env,
    [FromServices] ITokenGenerator tokenGenerator) : ControllerBase
{
    private AuthClientContext BuildClient() => new(
        HttpContext.TraceIdentifier,
        HttpContext.Request.Headers.UserAgent.FirstOrDefault(),
        HttpContext.Connection.RemoteIpAddress?.ToString(),
        HttpContext.Request.Cookies.TryGetValue(AuthCookieNames.MfaChallenge, out string? mfa) ? mfa : null,
        HttpContext.Request.Cookies.TryGetValue(AuthCookieNames.Refresh, out string? rt) ? rt : null);

    private IResult ApplyCookies(EduCare.BuildingBlocks.Application.Results.ServiceOutcome outcome, AuthCookieMutations cookies)
    {
        if (cookies.ShouldClearAuth) { AuthCookieHelper.ClearAuthCookies(HttpContext, env); }
        if (cookies.ShouldClearMfaChallenge) { HttpContext.Response.Cookies.Delete(AuthCookieNames.MfaChallenge, new CookieOptions { Path = "/api/v1/auth/mfa" }); }
        if (cookies.SessionToIssue is { } s) { AuthCookieHelper.IssueSessionCookies(HttpContext, env, tokenGenerator, s.RawSid, s.RawRt); }
        if (cookies.MfaChallengeToIssue is { } mc) { AuthCookieHelper.IssueMfaChallengeCookie(HttpContext, env, mc); }
        if (cookies.ShouldEnsureCsrf) { AuthCookieHelper.EnsureCsrfCookie(HttpContext, env, tokenGenerator, rotate: false); }
        return outcome.ToHttpResult(HttpContext);
    }


    [HttpGet("/api/v1/auth/csrf")]

    public IResult GetCsrfToken()

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(service.GetCsrfToken(BuildClient(), cookies), cookies);

    }



    [HttpPost("/api/v1/auth/register-tenant/request-otp")]
    [EnableRateLimiting("auth")]

    public async Task<IResult> RequestRegistrationOtpAsync([FromBody] RequestRegistrationOtpRequest request, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.RequestRegistrationOtpAsync(request, BuildClient(), cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/register-tenant")]
    [EnableRateLimiting("auth")]

    public async Task<IResult> RegisterTenantAsync([FromBody] RegisterTenantRequest request, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.RegisterTenantAsync(request, BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/verify-email")]
    [EnableRateLimiting("auth")]

    public async Task<IResult> VerifyEmailAsync([FromBody] VerifyEmailRequest request, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.VerifyEmailAsync(request, BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/login")]
    [EnableRateLimiting("auth")]

    public async Task<IResult> LoginAsync([FromBody] LoginRequest request, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.LoginAsync(request, BuildClient(), cookies, cancellationToken), cookies);

    }

    [HttpPost("/api/v1/platform/auth/login")]
    [EnableRateLimiting("auth")]
    public async Task<IResult> PlatformLoginAsync([FromBody] LoginRequest request, CancellationToken cancellationToken)
    {
        var cookies = new AuthCookieMutations();
        return ApplyCookies(await service.PlatformLoginAsync(request, BuildClient(), cookies, cancellationToken), cookies);
    }



    [HttpPost("/api/v1/auth/mfa/verify-login")]
    [HttpPost("/api/v1/auth/mfa/verify")]
    [EnableRateLimiting("auth")]

    public async Task<IResult> VerifyMfaLoginAsync([FromBody] MfaVerifyLoginRequest request, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.VerifyMfaLoginAsync(request, BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/refresh")]
    [EnableRateLimiting("auth")]

    public async Task<IResult> RefreshAsync(CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.RefreshAsync(BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/logout")]

    public async Task<IResult> LogoutAsync(CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.LogoutAsync(BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/logout-all")]

    public async Task<IResult> LogoutAllAsync(CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.LogoutAllAsync(BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/switch-context")]
    [HttpPost("/api/v1/auth/switch-tenant")]

    public async Task<IResult> SwitchContextAsync([FromBody] SwitchContextRequest request, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.SwitchContextAsync(request, BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/step-up")]
    [EnableRateLimiting("auth")]

    public async Task<IResult> StepUpAsync([FromBody] StepUpRequest request, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.StepUpAsync(request, BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/forgot-password")]
    [EnableRateLimiting("auth")]

    public async Task<IResult> ForgotPasswordAsync([FromBody] ForgotPasswordRequest request, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.ForgotPasswordAsync(request, BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/reset-password")]
    [EnableRateLimiting("auth")]

    public async Task<IResult> ResetPasswordAsync([FromBody] ResetPasswordRequest request, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.ResetPasswordAsync(request, BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/change-password")]
    [EnableRateLimiting("auth")]

    public async Task<IResult> ChangePasswordAsync([FromBody] ChangePasswordRequest request, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.ChangePasswordAsync(request, BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpGet("/api/v1/auth/me")]

    public async Task<IResult> GetMeAsync(CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.GetMeAsync(BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpGet("/api/v1/auth/sessions")]

    public async Task<IResult> ListSessionsAsync(CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.ListSessionsAsync(BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpDelete("/api/v1/auth/sessions/{sessionId:guid}")]

    public async Task<IResult> RevokeSessionAsync([FromRoute] Guid sessionId, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.RevokeSessionAsync(sessionId, BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/mfa/totp/setup")]

    public async Task<IResult> SetupTotpAsync(CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.SetupTotpAsync(BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/mfa/totp/confirm")]
    [HttpPost("/api/v1/auth/mfa/totp/enable")]

    public async Task<IResult> ConfirmTotpAsync([FromBody] ConfirmTotpRequest request, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.ConfirmTotpAsync(request, BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/mfa/totp/disable")]
    [HttpPost("/api/v1/auth/mfa/disable")]

    public async Task<IResult> DisableTotpAsync([FromBody] DisableTotpRequest request, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.DisableTotpAsync(request, BuildClient(), cookies, cancellationToken), cookies);

    }



    [HttpPost("/api/v1/auth/invitations/accept")]
    [EnableRateLimiting("auth")]

    public async Task<IResult> AcceptInvitationAsync([FromBody] AcceptInvitationRequest request, CancellationToken cancellationToken)

    {

        var cookies = new AuthCookieMutations();

        return ApplyCookies(await service.AcceptInvitationAsync(request, BuildClient(), cookies, cancellationToken), cookies);

    }

}

