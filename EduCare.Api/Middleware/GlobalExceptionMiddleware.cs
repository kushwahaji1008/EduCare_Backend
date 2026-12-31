using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace EduCare.Api.Middleware;

/// <summary>
/// Thin host-level exception boundary forwarding unhandled exceptions to the registered
/// BuildingBlocks.Observability IExceptionHandler (RFC 9457 ProblemDetails with correlation IDs).
/// </summary>
public sealed class GlobalExceptionMiddleware(RequestDelegate next, IExceptionHandler handler)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex) when (!context.Response.HasStarted)
        {
            bool handled = await handler.TryHandleAsync(context, ex, context.RequestAborted);
            if (!handled)
            {
                throw;
            }
        }
    }
}
