using Asp.Versioning;
using EduCare.Api.Middleware;
using EduCare.Api.Security;
using EduCare.BuildingBlocks.Infrastructure.Observability;
using EduCare.BuildingBlocks.Observability;
using EduCare.BuildingBlocks.Persistence;
using EduCare.BuildingBlocks.Security;
using EduCare.HostComposition;
using EduCare.Modules.Identity.Security;
using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Normalize separate Docker vs. MonsterASP.NET PostgreSQL URIs/strings into ConnectionStrings:Default & Migrations
builder.Configuration.ApplyEduCareDatabaseConfiguration(builder.Configuration, builder.Environment.EnvironmentName);

if (args.Contains("--migrate", StringComparer.OrdinalIgnoreCase))
{
    await HostModuleRegistrationExtensions.RunEduCareMigrationsAsync(builder.Configuration);
    builder.Services.AddEduCareAllModules(builder.Configuration, includeWorkers: false, includeWebControllers: false);
    if (builder.Configuration.GetValue("DataProtection:PersistInPostgres", defaultValue: true))
    {
        builder.Services.AddDataProtection().SetApplicationName("EduCare");
        builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
            new ConfigureOptions<KeyManagementOptions>(options =>
                options.XmlRepository = new PostgresDataProtectionXmlRepository(
                    sp.GetRequiredService<IServiceScopeFactory>())));
    }

    await using var migrateHost = builder.Build();
    await using var migrateScope = migrateHost.Services.CreateAsyncScope();
    await migrateScope.ServiceProvider
        .GetRequiredService<EduCare.BuildingBlocks.Abstractions.MultiTenancy.ITenantDatabaseProvisioner>()
        .RunFleetMigrationsAsync();
    return;
}

if (args.Contains("--bootstrap-superadmin", StringComparer.OrdinalIgnoreCase))
{
    string? email = builder.Configuration["EDUCARE_BOOTSTRAP_ADMIN_EMAIL"];
    string? fullName = builder.Configuration["EDUCARE_BOOTSTRAP_ADMIN_NAME"] ?? "Platform Super Admin";
    string? password = builder.Configuration["EDUCARE_BOOTSTRAP_ADMIN_PASSWORD"];
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
    {
        throw new InvalidOperationException("Set EDUCARE_BOOTSTRAP_ADMIN_EMAIL and EDUCARE_BOOTSTRAP_ADMIN_PASSWORD environment variables before running --bootstrap-superadmin.");
    }

    var (pwOk, pwErr) = PasswordPolicy.Validate(password);
    if (!pwOk)
    {
        throw new InvalidOperationException(pwErr);
    }

    builder.Services.AddEduCareAllModules(builder.Configuration, includeWorkers: false, includeWebControllers: false);
    await using var bootHost = builder.Build();
    await using var bootScope = bootHost.Services.CreateAsyncScope();
    var idDb = bootScope.ServiceProvider.GetRequiredService<EduCare.Modules.Identity.Persistence.IdentityDbContext>();
    var hasher = bootScope.ServiceProvider.GetRequiredService<EduCare.BuildingBlocks.Application.Security.IPasswordHasher>();
    string normalized = email.Trim().ToUpperInvariant();
    if (!await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(idDb.Users, u => u.NormalizedEmail == normalized))
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        idDb.Users.Add(new EduCare.Modules.Identity.Domain.User
        {
            Email = email.Trim().ToLowerInvariant(),
            NormalizedEmail = normalized,
            FullName = fullName.Trim(),
            PasswordHash = hasher.HashPassword(password),
            IsEmailVerified = true,
            EmailVerifiedAtUtc = now,
            IsActive = true,
            MustChangePassword = false,
            IsPlatformSuperAdmin = true,
            PlatformRoleCode = EduCare.BuildingBlocks.Abstractions.Security.RoleCodes.PlatformSuperAdmin,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        });
        await idDb.SaveChangesAsync();
        Console.WriteLine($"Bootstrapped PlatformSuperAdmin '{email.Trim().ToLowerInvariant()}'.");
    }
    else
    {
        Console.WriteLine($"User '{email.Trim().ToLowerInvariant()}' already exists; skipped bootstrap.");
    }

    return;
}

builder.Host.UseEduCareSerilog();

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 10 * 1024 * 1024;
});

bool runWorkersInApi = builder.Configuration.GetValue<bool>("Outbox:Enabled");
bool persistDataProtectionKeys = builder.Configuration.GetValue("DataProtection:PersistInPostgres", defaultValue: true);
bool serveSpaFromWwwroot = builder.Configuration.GetValue<bool>("Spa:ServeFromWwwroot");

builder.Services.AddEduCareOpenTelemetry(builder.Configuration);
builder.Services.AddEduCareAllModules(builder.Configuration, includeWorkers: runWorkersInApi);

if (persistDataProtectionKeys)
{
    builder.Services.AddDataProtection()
        .SetApplicationName("EduCare");
    builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
        new ConfigureOptions<KeyManagementOptions>(options =>
            options.XmlRepository = new PostgresDataProtectionXmlRepository(
                sp.GetRequiredService<IServiceScopeFactory>())));
}

builder.Services.AddResponseCompression(options =>
{
    options.EnableForHttps = true;
    options.Providers.Add<BrotliCompressionProvider>();
    options.Providers.Add<GzipCompressionProvider>();
    options.MimeTypes = ResponseCompressionDefaults.MimeTypes.Concat(["application/json", "application/problem+json"]);
});
builder.Services.Configure<BrotliCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(o => o.Level = CompressionLevel.Fastest);

builder.Services.AddEduCareRateLimiting(builder.Environment);
builder.Services.AddEduCareHealthChecks(builder.Configuration);

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddApiVersioning(options =>
{
    options.DefaultApiVersion = new ApiVersion(1, 0);
    options.AssumeDefaultVersionWhenUnspecified = true;
    options.ReportApiVersions = true;
    options.ApiVersionReader = new UrlSegmentApiVersionReader();
})
.AddApiExplorer(options =>
{
    options.GroupNameFormat = "'v'VVV";
    options.SubstituteApiVersionInUrl = true;
})
.AddOpenApi();

string[] allowedOrigins = (builder.Configuration["EDUCARE_CORS_ALLOWED_ORIGINS"] ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
{
    options.AddPolicy("EduCareWeb", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials()
                .WithExposedHeaders(CorrelationIdMiddleware.HeaderName, VersionManifest.HeaderName);
        }
    });
});

if (!builder.Environment.IsDevelopment())
{
    builder.Services.AddHsts(options =>
    {
        options.Preload = true;
        options.IncludeSubDomains = true;
        options.MaxAge = TimeSpan.FromDays(365);
    });
}

var app = builder.Build();

app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
}

app.UseSerilogRequestLogging();
// Skip response compression on /api/v1/auth to avoid BREACH attacks on auth tokens/CSRF.
app.UseWhen(
    ctx => !ctx.Request.Path.StartsWithSegments("/api/v1/auth"),
    branch => branch.UseResponseCompression());
app.UseCors("EduCareWeb");
app.UseRateLimiter();
app.UseMiddleware<CsrfValidationMiddleware>();
app.UseMiddleware<SessionAuthenticationMiddleware>();
app.UseMiddleware<TenantLifecycleMiddleware>();
app.UseMiddleware<IdempotencyMiddleware>();

bool enableApiDocs = app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Swagger:Enabled");
if (enableApiDocs)
{
    app.MapOpenApi("/openapi/{documentName}.json").WithDocumentPerVersion();
    app.MapScalarApiReference("/scalar", o => o.WithTitle("EduCare API v1"));
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "EduCare API v1");
        o.RoutePrefix = "swagger";
        o.DocumentTitle = "EduCare API v1 — Swagger UI";
        o.DisplayRequestDuration();
        o.EnableTryItOutByDefault();
        o.EnablePersistAuthorization();
    });
}

if (serveSpaFromWwwroot && File.Exists(Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html")))
{
    app.UseDefaultFiles();
    app.UseStaticFiles();
}

app.MapEduCareHealthChecks();
app.MapEduCareEndpointsAndHubs();

if (serveSpaFromWwwroot && File.Exists(Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html")))
{
    app.MapFallbackToFile("{*path:regex(^(?!api/|health|hubs/|openapi|scalar|swagger).*$)}", "index.html");
}

await app.RunAsync();

public partial class Program;

namespace EduCare.Api
{
    /// <summary>Unique host marker type for WebApplicationFactory without colliding with module Program types.</summary>
    public sealed class EduCareApiEntryPoint;
}
