using System.Diagnostics;
using System.Text.RegularExpressions;
using EduCare.BuildingBlocks.Domain.Abstractions;
using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace EduCare.BuildingBlocks.Infrastructure.Observability;

/// <summary>
/// Propagates a sanitized X-Correlation-Id header on every HTTP request and response,
/// enriches Serilog LogContext and OpenTelemetry Activity tags (NFR-OBS-001).
/// </summary>
public sealed partial class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";

    [GeneratedRegex("^[a-zA-Z0-9._-]{8,128}$", RegexOptions.Compiled)]
    private static partial Regex ValidCorrelationIdRegex();

    public async Task InvokeAsync(HttpContext context, ICorrelationContextSetter correlationSetter)
    {
        string? incoming = context.Request.Headers[HeaderName].FirstOrDefault();
        string correlationId = !string.IsNullOrWhiteSpace(incoming) && ValidCorrelationIdRegex().IsMatch(incoming)
            ? incoming
            : (Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N"));

        context.TraceIdentifier = correlationId;
        context.Response.Headers[HeaderName] = correlationId;
        correlationSetter.SetCorrelationId(correlationId);

        Activity.Current?.SetTag("educare.correlation_id", correlationId);

        using (LogContext.PushProperty("CorrelationId", correlationId))
        using (LogContext.PushProperty("TraceId", Activity.Current?.TraceId.ToString()))
        {
            await next(context);
        }
    }
}
