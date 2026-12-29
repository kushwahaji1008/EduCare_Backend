using System.Security.Cryptography;
using System.Text;
using EduCore.BuildingBlocks.Abstractions.Security;
using EduCore.BuildingBlocks.Application.Results;
using EduCore.BuildingBlocks.Application.Security;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Hosting;

namespace EduCore.BuildingBlocks.Security;

public static class AuthCookieNames
{
    public const string Session = "educore_sid";
    public const string Refresh = "educore_rt";
    public const string MfaChallenge = "educore_mfa";
    public const string Csrf = "XSRF-TOKEN";
    public const string CsrfHeader = "X-CSRF-TOKEN";
}

public static class AuthCookieHelper
{
    public static void IssueSessionCookies(
        HttpContext context,
        IHostEnvironment env,
        ITokenGenerator tokenGenerator,
        string rawSessionToken,
        string rawRefreshToken)
    {
        bool requireHttps = !env.IsDevelopment();

        context.Response.Cookies.Append(AuthCookieNames.Session, rawSessionToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = requireHttps || context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = TimeSpan.FromHours(24),
            IsEssential = true
        });

        context.Response.Cookies.Append(AuthCookieNames.Refresh, rawRefreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = requireHttps || context.Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/api/v1/auth",
            MaxAge = TimeSpan.FromDays(14),
            IsEssential = true
        });

        EnsureCsrfCookie(context, env, tokenGenerator, rotate: true);
    }

    public static string EnsureCsrfCookie(
        HttpContext context,
        IHostEnvironment env,
        ITokenGenerator tokenGenerator,
        bool rotate = false)
    {
        if (!rotate && context.Request.Cookies.TryGetValue(AuthCookieNames.Csrf, out string? existing) && !string.IsNullOrWhiteSpace(existing))
        {
            return existing;
        }

        string token = tokenGenerator.GenerateOpaqueToken(24);
        context.Response.Cookies.Append(AuthCookieNames.Csrf, token, new CookieOptions
        {
            HttpOnly = false,
            Secure = !env.IsDevelopment() || context.Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            MaxAge = TimeSpan.FromDays(14),
            IsEssential = true
        });

        return token;
    }

    public static void IssueMfaChallengeCookie(HttpContext context, IHostEnvironment env, string challengeValue)
    {
        context.Response.Cookies.Append(AuthCookieNames.MfaChallenge, challengeValue, new CookieOptions
        {
            HttpOnly = true,
            Secure = !env.IsDevelopment() || context.Request.IsHttps,
            SameSite = SameSiteMode.Strict,
            Path = "/api/v1/auth/mfa",
            MaxAge = TimeSpan.FromMinutes(5),
            IsEssential = true
        });
    }

    public static void ClearAuthCookies(HttpContext context, IHostEnvironment env)
    {
        bool secure = !env.IsDevelopment() || context.Request.IsHttps;
        context.Response.Cookies.Delete(AuthCookieNames.Session, new CookieOptions { Path = "/", Secure = secure, HttpOnly = true, SameSite = SameSiteMode.Lax });
        context.Response.Cookies.Delete(AuthCookieNames.Refresh, new CookieOptions { Path = "/api/v1/auth", Secure = secure, HttpOnly = true, SameSite = SameSiteMode.Strict });
        context.Response.Cookies.Delete(AuthCookieNames.MfaChallenge, new CookieOptions { Path = "/api/v1/auth/mfa", Secure = secure, HttpOnly = true, SameSite = SameSiteMode.Strict });
    }
}

/// <summary>
/// Double-submit CSRF enforcement for all state-changing API requests carrying a browser session
/// or refresh cookie (SEC-IAM-002). Uses constant-time comparison.
/// </summary>
public sealed class CsrfValidationMiddleware(RequestDelegate next)
{
    private static readonly string[] ExemptPaths =
    [
        "/api/v1/auth/login",
        "/api/v1/platform/auth/login",
        "/api/v1/auth/register-tenant",
        "/api/v1/auth/register-tenant/request-otp",
        "/api/v1/auth/verify-email",
        "/api/v1/auth/forgot-password",
        "/api/v1/auth/reset-password",
        "/api/v1/auth/mfa/verify-login",
        "/api/v1/auth/invitations/accept",
        "/api/v1/payments/webhooks/razorpay"
    ];

    public async Task InvokeAsync(HttpContext context)
    {
        string method = context.Request.Method;
        bool isStateChanging = !HttpMethods.IsGet(method)
            && !HttpMethods.IsHead(method)
            && !HttpMethods.IsOptions(method)
            && !HttpMethods.IsTrace(method);

        if (isStateChanging && context.Request.Path.StartsWithSegments("/api"))
        {
            bool hasAuthCookie = context.Request.Cookies.ContainsKey(AuthCookieNames.Session)
                || context.Request.Cookies.ContainsKey(AuthCookieNames.Refresh);

            bool isExempt = ExemptPaths.Any(p =>
                context.Request.Path.Equals(p, StringComparison.OrdinalIgnoreCase));

            if (hasAuthCookie && !isExempt)
            {
                string? cookieToken = context.Request.Cookies[AuthCookieNames.Csrf];
                string? headerToken = context.Request.Headers[AuthCookieNames.CsrfHeader].FirstOrDefault();

                bool valid = !string.IsNullOrWhiteSpace(cookieToken)
                    && !string.IsNullOrWhiteSpace(headerToken)
                    && CryptographicOperations.FixedTimeEquals(
                        Encoding.UTF8.GetBytes(cookieToken),
                        Encoding.UTF8.GetBytes(headerToken));

                if (!valid)
                {
                    var problem = new ProblemDetails
                    {
                        Status = StatusCodes.Status403Forbidden,
                        Title = "CSRF validation failed",
                        Detail = "A valid X-CSRF-TOKEN header matching the XSRF-TOKEN cookie is required.",
                        Instance = context.Request.Path
                    };
                    problem.Extensions["errorCode"] = "CSRF_INVALID";
                    problem.Extensions["correlationId"] = context.TraceIdentifier;
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    await context.Response.WriteAsJsonAsync(problem, context.RequestAborted);
                    return;
                }
            }
        }

        await next(context);
    }
}

public static class EndpointAuthzHelper
{
    public static IResult Problem(HttpContext http, int status, string code, string title, string detail)
    {
        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail,
            Instance = http.Request.Path
        };
        problem.Extensions["errorCode"] = code;
        problem.Extensions["correlationId"] = http.TraceIdentifier;
        return Results.Json(problem, statusCode: status);
    }

    public static (AuthenticatedSessionSnapshot? Session, IResult? Error) RequireAuthenticated(
        HttpContext http,
        IAuthorizationPolicyContext authz,
        bool allowDuringMfaSetup = false)
    {
        var session = authz.CurrentSession;
        if (session is null)
        {
            return (null, Problem(http, StatusCodes.Status401Unauthorized, "UNAUTHENTICATED", "Authentication required", "Please sign in to continue."));
        }

        if (session.MfaSetupRequired && !allowDuringMfaSetup)
        {
            return (null, Problem(http, StatusCodes.Status403Forbidden, "MFA_SETUP_REQUIRED", "MFA enrollment required", "Your role requires MFA enrollment before accessing this resource."));
        }

        return (session, null);
    }

    public static (AuthenticatedSessionSnapshot? Session, IResult? Error) RequirePermission(
        HttpContext http,
        IAuthorizationPolicyContext authz,
        string permissionCode,
        bool requireTenantScope = false,
        bool requirePlatformScope = false)
    {
        var (session, authError) = RequireAuthenticated(http, authz);
        if (authError is not null || session is null)
        {
            return (null, authError);
        }

        if (requirePlatformScope && !session.IsPlatformMode)
        {
            return (null, Problem(http, StatusCodes.Status403Forbidden, "PLATFORM_SCOPE_REQUIRED", "Platform scope required", "Switch to Platform Control Plane context to perform this action."));
        }

        if (requireTenantScope && !session.ActiveTenantId.HasValue)
        {
            return (null, Problem(http, StatusCodes.Status403Forbidden, "TENANT_SCOPE_REQUIRED", "Tenant scope required", "Select an active institution tenant to perform this action."));
        }

        if (!authz.HasPermission(permissionCode))
        {
            return (null, Problem(http, StatusCodes.Status403Forbidden, "FORBIDDEN", "Access denied", $"Missing required permission '{permissionCode}'."));
        }

        return (session, null);
    }
}

/// <summary>
/// Executes ASP.NET Core minimal-API IResult instances returned from module [ApiController]
/// actions directly so status codes, Location headers, and RFC 9457 ProblemDetails remain exact.
/// </summary>
public sealed class EduCoreHttpResultFilter : IAsyncResultFilter
{
    public async Task OnResultExecutionAsync(ResultExecutingContext context, ResultExecutionDelegate next)
    {
        if (context.Result is ObjectResult { Value: IResult httpResult })
        {
            await httpResult.ExecuteAsync(context.HttpContext);
            return;
        }

        await next();
    }
}

public static class ServiceOutcomeHttpExtensions
{
    public static IResult ToHttpResult(this ServiceOutcome outcome, HttpContext http)
    {
        if (outcome.ErrorCode is not null)
        {
            return EndpointAuthzHelper.Problem(http, outcome.StatusCode, outcome.ErrorCode, outcome.Title ?? "Request failed", outcome.Detail ?? "The request could not be completed.");
        }

        if (outcome.FileBytes is not null)
        {
            return Results.File(outcome.FileBytes, outcome.ContentType ?? "application/octet-stream", outcome.FileName);
        }

        if (outcome.TextContent is not null)
        {
            return Results.Text(outcome.TextContent, outcome.ContentType ?? "text/plain", Encoding.UTF8);
        }

        if (outcome.StatusCode == StatusCodes.Status201Created)
        {
            return Results.Created(outcome.Location ?? http.Request.Path.Value ?? string.Empty, outcome.Body);
        }

        return Results.Json(outcome.Body, statusCode: outcome.StatusCode);
    }
}
