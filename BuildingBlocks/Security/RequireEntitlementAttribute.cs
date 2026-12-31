using EduCare.BuildingBlocks.Abstractions.Entitlements;
using EduCare.BuildingBlocks.Abstractions.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.BuildingBlocks.Security;

/// <summary>
/// Marks an action inside an entitlement-gated controller as exempt from entitlement checks
/// (for anonymous webhooks, public enquiry capture, or signed ticket redemption).
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class SkipEntitlementAttribute : Attribute;

/// <summary>
/// Runtime SaaS entitlement filter enforcing the 18 dynamic service.* feature keys
/// resolved from PostgreSQL + Redis via <see cref="IEntitlementResolver"/>.
/// Never checks hardcoded plan names.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public sealed class RequireEntitlementAttribute(string featureKey) : Attribute, IAsyncActionFilter
{
    public string FeatureKey { get; } = featureKey;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var metadata = context.ActionDescriptor.EndpointMetadata;
        if (metadata.Any(m => m is IAllowAnonymous or AllowAnonymousAttribute or SkipEntitlementAttribute))
        {
            await next();
            return;
        }

        var authz = context.HttpContext.RequestServices.GetService<IAuthorizationPolicyContext>();
        var session = authz?.CurrentSession;

        // Unauthenticated or platform-mode requests proceed so standard 401/403 scope guards run.
        if (session is null || session.IsPlatformMode || !session.ActiveTenantId.HasValue)
        {
            await next();
            return;
        }

        var resolver = context.HttpContext.RequestServices.GetRequiredService<IEntitlementResolver>();
        bool enabled = await resolver.IsEnabledAsync(session.ActiveTenantId.Value, FeatureKey, context.HttpContext.RequestAborted);

        if (!enabled)
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Title = "Feature not included in your plan",
                Detail = $"Your institution does not have an active entitlement for '{FeatureKey}'. Upgrade your subscription or request an add-on.",
                Instance = context.HttpContext.Request.Path
            };
            problem.Extensions["code"] = "ENTITLEMENT_REQUIRED";
            problem.Extensions["errorCode"] = "ENTITLEMENT_REQUIRED";
            problem.Extensions["featureKey"] = FeatureKey;
            problem.Extensions["correlationId"] = context.HttpContext.TraceIdentifier;

            context.Result = new ObjectResult(problem) { StatusCode = StatusCodes.Status403Forbidden };
            return;
        }

        await next();
    }
}
