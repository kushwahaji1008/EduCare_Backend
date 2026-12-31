using System.Globalization;
using EduCare.BuildingBlocks.Application.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Formatting.Compact;

namespace EduCare.BuildingBlocks.Infrastructure.Observability;

/// <summary>
/// Redacts passwords, OTPs, bearer tokens, secrets, CVVs, and PINs from structured logs (SEC-AUD-002).
/// </summary>
public sealed class SensitiveDataRedactingEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        var keysToRedact = logEvent.Properties.Keys
            .Where(DataMasking.IsSensitiveKey)
            .ToArray();

        foreach (string key in keysToRedact)
        {
            logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(key, "[REDACTED]"));
        }
    }
}

public static class ObservabilityExtensions
{
    public static IHostBuilder UseEduCareSerilog(this IHostBuilder hostBuilder) =>
        hostBuilder.UseSerilog((context, services, loggerConfig) =>
        {
            string serviceName = context.Configuration["EDUCARE_SERVICE_NAME"] ?? "educare-api";

            loggerConfig
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext()
                .Enrich.WithEnvironmentName()
                .Enrich.With<SensitiveDataRedactingEnricher>()
                .Enrich.WithProperty("ServiceName", serviceName)
                .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
                .MinimumLevel.Override("Microsoft.EntityFrameworkCore.Database.Command", LogEventLevel.Warning);

            if (context.HostingEnvironment.IsDevelopment())
            {
                loggerConfig.WriteTo.Console(
                    outputTemplate: "[{Timestamp:yyyy-MM-ddTHH:mm:ss.fffZ} {Level:u3}] [{CorrelationId}] {Message:lj}{NewLine}{Exception}",
                    formatProvider: CultureInfo.InvariantCulture);
            }
            else
            {
                loggerConfig.WriteTo.Console(new RenderedCompactJsonFormatter());
            }
        });

    public static IServiceCollection AddEduCareOpenTelemetry(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        string serviceName = configuration["EDUCARE_SERVICE_NAME"] ?? "educare-api";
        string? otlpEndpoint = configuration["Observability:OtlpEndpoint"];

        var otelBuilder = services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(serviceName))
            .WithTracing(tracing =>
            {
                tracing
                    .AddAspNetCoreInstrumentation(o =>
                    {
                        o.RecordException = false;
                        o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health/live");
                    })
                    .AddHttpClientInstrumentation();

                if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                {
                    tracing.AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint));
                }
            })
            .WithMetrics(metrics =>
            {
                metrics
                    .AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation();

                if (!string.IsNullOrWhiteSpace(otlpEndpoint))
                {
                    metrics.AddOtlpExporter(o => o.Endpoint = new Uri(otlpEndpoint));
                }
            });

        _ = otelBuilder;
        return services;
    }
}
