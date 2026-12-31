using EduCare.BuildingBlocks.Abstractions.MultiTenancy;
using EduCare.BuildingBlocks.Domain.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace EduCare.BuildingBlocks.Observability;

/// <summary>
/// Converts unhandled exceptions into RFC 9457 ProblemDetails with stable error codes
/// and correlation IDs. Never exposes stack traces, SQL text, or secrets (SRS §14, SEC-API-001).
/// </summary>
public sealed class GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        string correlationId = httpContext.TraceIdentifier;

        var (statusCode, errorCode, title, detail) = exception switch
        {
            TenantContextMissingException ex => (
                StatusCodes.Status403Forbidden,
                ex.ErrorCode,
                "Tenant context required",
                "This operation requires an active verified tenant context."),
            TenantDatabaseUnavailableException ex => (
                StatusCodes.Status503ServiceUnavailable,
                ex.ErrorCode,
                "Tenant database unavailable",
                ex.Message),
            ConfigurationMissingException ex => (
                StatusCodes.Status503ServiceUnavailable,
                ex.ErrorCode,
                "Service configuration incomplete",
                ex.Message),
            DomainException ex => (
                StatusCodes.Status400BadRequest,
                ex.ErrorCode,
                "Request rejected by domain rule",
                ex.Message),
            BadHttpRequestException => (
                StatusCodes.Status400BadRequest,
                "INVALID_REQUEST",
                "Invalid HTTP request",
                "The request payload could not be parsed or exceeded configured limits."),
            _ => (
                StatusCodes.Status500InternalServerError,
                "INTERNAL_ERROR",
                "An unexpected error occurred",
                "The request could not be completed. Quote the correlationId when contacting support.")
        };

        if (statusCode >= 500)
        {
            logger.LogError(exception, "Unhandled error mapped to {StatusCode} ({ErrorCode}) with CorrelationId {CorrelationId}",
                statusCode, errorCode, correlationId);
        }
        else
        {
            logger.LogWarning("Handled domain/request error {StatusCode} ({ErrorCode}) with CorrelationId {CorrelationId}",
                statusCode, errorCode, correlationId);
        }

        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = httpContext.Request.Path
        };
        problem.Extensions["errorCode"] = errorCode;
        problem.Extensions["correlationId"] = correlationId;

        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(problem, cancellationToken);
        return true;
    }
}
