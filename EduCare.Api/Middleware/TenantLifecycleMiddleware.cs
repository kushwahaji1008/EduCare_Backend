using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Abstractions.Security;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.Api.Middleware;

/// <summary>
/// Blocks mutating tenant-plane requests when a tenant's lifecycle status is Suspended,
/// RestrictedReadOnly, Offboarding, or Closed, while still permitting read-only billing,
/// auth, support, export, and offboarding inspection routes.
/// Uses the Redis-cached <see cref="IEntitlementResolver"/> so warm requests incur zero extra DB hits.
/// </summary>
public sealed class TenantLifecycleMiddleware(RequestDelegate next)
{
    private static readonly string[] ExemptPrefixes =
    [
        "/api/v1/auth",
        "/api/v1/support",
        "/api/v1/platform",
        "/api/v1/health",
        "/api/v1/system",
        "/api/v1/tenants/current/export",
        "/api/v1/tenant/exports",
        "/api/v1/tenants/current/offboard",
        "/api/v1/tenant/offboarding",
        "/api/v1/tenants/current/subscription",
        "/api/v1/tenant/subscription",
        "/api/v1/subscriptions"
    ];

    public async Task InvokeAsync(HttpContext context)
    {
        string method = context.Request.Method;
        if (HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method))
        {
            await next(context);
            return;
        }

        string path = context.Request.Path.Value ?? string.Empty;
        if (!path.StartsWith("/api/v1/", StringComparison.OrdinalIgnoreCase)
            || ExemptPrefixes.Any(p => path.StartsWith(p, StringComparison.OrdinalIgnoreCase)))
        {
            await next(context);
            return;
        }

        var authz = context.RequestServices.GetService<IAuthorizationPolicyContext>();
        var session = authz?.CurrentSession;
        if (session is null || session.IsPlatformMode || !session.ActiveTenantId.HasValue)
        {
            await next(context);
            return;
        }

        var resolver = context.RequestServices.GetService<IEntitlementResolver>();
        if (resolver is null)
        {
            await next(context);
            return;
        }

        var resolved = await resolver.ResolveAsync(session.ActiveTenantId.Value, context.RequestAborted);
        string status = resolved.TenantStatus ?? "Active";

        if (resolved.IsTrialExpired)
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status402PaymentRequired,
                Title = "Free trial expired",
                Detail = "Your 7-day free trial has ended. Choose a subscription plan to continue using EduCare.",
                Instance = path
            };
            problem.Extensions["code"] = "TRIAL_EXPIRED";
            problem.Extensions["errorCode"] = "TRIAL_EXPIRED";
            problem.Extensions["trialEndsAtUtc"] = resolved.TrialEndsAtUtc;
            problem.Extensions["correlationId"] = context.TraceIdentifier;

            context.Response.StatusCode = StatusCodes.Status402PaymentRequired;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(problem, context.RequestAborted);
            return;
        }

        if (status is "Suspended" or "RestrictedReadOnly" or "Offboarding" or "Closed")
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Institution access restricted",
                Detail = $"Write operations are disabled while your institution status is '{status}'. Billing, data export, and support remain accessible to authorized administrators.",
                Instance = path
            };
            problem.Extensions["code"] = "TENANT_SUSPENDED";
            problem.Extensions["errorCode"] = "TENANT_SUSPENDED";
            problem.Extensions["tenantStatus"] = status;
            problem.Extensions["correlationId"] = context.TraceIdentifier;

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsJsonAsync(problem, context.RequestAborted);
            return;
        }

        await next(context);
    }
}
