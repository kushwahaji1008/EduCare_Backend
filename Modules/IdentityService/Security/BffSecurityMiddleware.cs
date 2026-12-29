using EduCore.BuildingBlocks.Abstractions.Security;
using EduCore.BuildingBlocks.Infrastructure.Context;
using EduCore.BuildingBlocks.Security;
using EduCore.Modules.Identity.Services;
using Microsoft.AspNetCore.Http;

namespace EduCore.Modules.Identity.Security;

/// <summary>
/// Authenticates browser requests strictly from the HttpOnly session cookie (SEC-IAM-002).
/// Never reads client-supplied TenantId headers or Authorization bearer tokens from localStorage.
/// </summary>
public sealed class SessionAuthenticationMiddleware(RequestDelegate next)
{
    private static readonly string[] AllowedDuringPasswordChange =
    [
        "/api/v1/auth/me",
        "/api/v1/auth/change-password",
        "/api/v1/auth/logout",
        "/api/v1/auth/logout-all",
        "/api/v1/auth/csrf",
        "/api/v1/auth/refresh",
        "/api/v1/system/info",
        "/health",
        "/health/live",
        "/health/ready"
    ];

    public async Task InvokeAsync(
        HttpContext context,
        ISessionAuthenticator authenticator,
        AuthorizationPolicyContext policyContext,
        ScopedTenantContext tenantContext,
        ScopedCurrentActor currentActor)
    {
        tenantContext.Clear();
        currentActor.SetActor(null, "anonymous", isAuthenticated: false);
        policyContext.SetSession(null);

        if (context.Request.Cookies.TryGetValue(AuthCookieNames.Session, out string? rawSessionToken)
            && !string.IsNullOrWhiteSpace(rawSessionToken))
        {
            var snapshot = await authenticator.AuthenticateSessionTokenAsync(rawSessionToken, context.RequestAborted);
            if (snapshot is not null)
            {
                policyContext.SetSession(snapshot);
                if (snapshot.IsPlatformMode && (snapshot.IsPlatformSuperAdmin || snapshot.IsPlatformSupportAgent || !string.IsNullOrEmpty(snapshot.PlatformRoleCode)))
                {
                    tenantContext.SetPlatformScope();
                    currentActor.SetActor(snapshot.UserId, "platform-admin", isAuthenticated: true);
                }
                else if (snapshot.ActiveTenantId.HasValue)
                {
                    tenantContext.SetVerifiedTenant(snapshot.ActiveTenantId.Value, snapshot.ActiveBranchId);
                    currentActor.SetActor(snapshot.UserId, "user", isAuthenticated: true);
                }
                else
                {
                    currentActor.SetActor(snapshot.UserId, "user", isAuthenticated: true);
                }

                if (snapshot.MustChangePassword
                    && context.Request.Path.StartsWithSegments("/api", StringComparison.OrdinalIgnoreCase)
                    && !AllowedDuringPasswordChange.Any(p => context.Request.Path.Equals(p, StringComparison.OrdinalIgnoreCase)))
                {
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsJsonAsync(new
                    {
                        errorCode = "PASSWORD_CHANGE_REQUIRED",
                        title = "Password change required",
                        detail = "You must change your temporary password before accessing EduCore.",
                        correlationId = context.TraceIdentifier
                    }, context.RequestAborted);
                    return;
                }
            }
        }

        await next(context);
    }
}
