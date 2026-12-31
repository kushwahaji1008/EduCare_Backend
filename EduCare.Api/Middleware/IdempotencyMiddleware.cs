using EduCare.BuildingBlocks.Abstractions.Security;
using Microsoft.AspNetCore.Mvc;
using StackExchange.Redis;

namespace EduCare.Api.Middleware;

/// <summary>
/// Atomic Redis-backed duplicate-submission guard for state-changing requests carrying
/// the X-Idempotency-Key header. Prevents double-click / double-submit mutations across
/// horizontally scaled API instances in &lt;2ms without blocking unrelated traffic.
/// </summary>
public sealed class IdempotencyMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Idempotency-Key";
    private static readonly TimeSpan LockTtl = TimeSpan.FromSeconds(15);

    public async Task InvokeAsync(HttpContext context)
    {
        string method = context.Request.Method;
        bool isMutation = HttpMethods.IsPost(method)
            || HttpMethods.IsPut(method)
            || HttpMethods.IsPatch(method)
            || HttpMethods.IsDelete(method);

        if (!isMutation || !context.Request.Path.StartsWithSegments("/api"))
        {
            await next(context);
            return;
        }

        string? rawKey = context.Request.Headers[HeaderName].FirstOrDefault()?.Trim();
        if (string.IsNullOrEmpty(rawKey) || rawKey.Length < 8 || rawKey.Length > 128)
        {
            await next(context);
            return;
        }

        var multiplexer = context.RequestServices.GetService<IConnectionMultiplexer>();
        if (multiplexer is null || !multiplexer.IsConnected)
        {
            await next(context);
            return;
        }

        var authz = context.RequestServices.GetService<IAuthorizationPolicyContext>();
        string actorScope = authz?.CurrentSession?.UserId.ToString("N")
            ?? context.Connection.RemoteIpAddress?.ToString()
            ?? "anon";

        string redisKey = $"educare:idem:{actorScope}:{method}:{context.Request.Path.Value}:{rawKey}";
        var db = multiplexer.GetDatabase();
        bool acquired = await db.StringSetAsync(redisKey, "1", LockTtl, When.NotExists);

        if (!acquired)
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Duplicate request prevented",
                Detail = "This action is already being processed or was just submitted. Please wait a moment.",
                Instance = context.Request.Path
            };
            problem.Extensions["code"] = "DUPLICATE_REQUEST";
            problem.Extensions["errorCode"] = "DUPLICATE_REQUEST";
            problem.Extensions["correlationId"] = context.TraceIdentifier;
            context.Response.StatusCode = StatusCodes.Status409Conflict;
            await context.Response.WriteAsJsonAsync(problem, context.RequestAborted);
            return;
        }

        try
        {
            await next(context);
            if (context.Response.StatusCode >= StatusCodes.Status500InternalServerError)
            {
                await db.KeyDeleteAsync(redisKey);
            }
        }
        catch
        {
            await db.KeyDeleteAsync(redisKey);
            throw;
        }
    }
}
