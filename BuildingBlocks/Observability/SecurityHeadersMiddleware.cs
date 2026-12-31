using Microsoft.Extensions.Configuration;

namespace EduCare.BuildingBlocks.Observability;

/// <summary>
/// Applies explicit security response headers on all API responses (SEC-API-003).
/// </summary>
public sealed class SecurityHeadersMiddleware(
    RequestDelegate next,
    IHostEnvironment environment,
    IConfiguration configuration)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var headers = context.Response.Headers;
        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "accelerometer=(), camera=(), geolocation=(), gyroscope=(), magnetometer=(), microphone=(), payment=(), usb=()";
        headers["Cross-Origin-Opener-Policy"] = "same-origin";
        headers["Cross-Origin-Resource-Policy"] = "same-origin";
        headers["X-Permitted-Cross-Domain-Policies"] = "none";
        headers[VersionManifest.HeaderName] = VersionManifest.Current.Platform;

        if (context.Request.Path.StartsWithSegments("/api"))
        {
            headers["Cache-Control"] = "no-store, private";
            headers["Pragma"] = "no-cache";
        }

        bool docsEnabled = environment.IsDevelopment() || configuration.GetValue<bool>("Swagger:Enabled");
        bool isApiDocs = docsEnabled
            && (context.Request.Path.StartsWithSegments("/swagger")
                || context.Request.Path.StartsWithSegments("/scalar")
                || context.Request.Path.StartsWithSegments("/openapi"));

        if (!isApiDocs)
        {
            headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'; base-uri 'none'";
        }

        await next(context);
    }
}
