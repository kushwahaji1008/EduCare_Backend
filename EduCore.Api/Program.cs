using Asp.Versioning;
using EduCore.Api.Middleware;
using EduCore.Api.Security;
using EduCore.BuildingBlocks.Infrastructure.Observability;
using EduCore.BuildingBlocks.Observability;
using EduCore.BuildingBlocks.Persistence;
using EduCore.BuildingBlocks.Security;
using EduCore.HostComposition;
using EduCore.Modules.Identity.Security;
using System.IO.Compression;
using Microsoft.AspNetCore.ResponseCompression;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Normalize separate Docker vs. MonsterASP.NET PostgreSQL URIs/strings into ConnectionStrings:Default & Migrations
builder.Configuration.ApplyEduCoreDatabaseConfiguration(builder.Configuration, builder.Environment.EnvironmentName);

if (args.Contains("--migrate", StringComparer.OrdinalIgnoreCase))
{
    await HostModuleRegistrationExtensions.RunEduCoreMigrationsAsync(builder.Configuration);
    builder.Services.AddEduCoreAllModules(builder.Configuration, includeWorkers: false, includeWebControllers: false);
    if (builder.Configuration.GetValue("DataProtection:PersistInPostgres", defaultValue: true))
    {
        builder.Services.AddDataProtection().SetApplicationName("EduCore");
        builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(sp =>
            new ConfigureOptions<KeyManagementOptions>(options =>
                options.XmlRepository = new PostgresDataProtectionXmlRepository(
                    sp.GetRequiredService<IServiceScopeFactory>())));
    }

    await using var migrateHost = builder.Build();
    await using var migrateScope = migrateHost.Services.CreateAsyncScope();
    await migrateScope.ServiceProvider
        .GetRequiredService<EduCore.BuildingBlocks.Abstractions.MultiTenancy.ITenantDatabaseProvisioner>()
        .RunFleetMigrationsAsync();
    return;
}

if (args.Contains("--bootstrap-superadmin", StringComparer.OrdinalIgnoreCase))
{
    string? email = builder.Configuration["EDUCORE_BOOTSTRAP_ADMIN_EMAIL"];
    string? fullName = builder.Configuration["EDUCORE_BOOTSTRAP_ADMIN_NAME"] ?? "Platform Super Admin";
    string? password = builder.Configuration["EDUCORE_BOOTSTRAP_ADMIN_PASSWORD"];
    if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
    {
        throw new InvalidOperationException("Set EDUCORE_BOOTSTRAP_ADMIN_EMAIL and EDUCORE_BOOTSTRAP_ADMIN_PASSWORD environment variables before running --bootstrap-superadmin.");
    }

    var (pwOk, pwErr) = PasswordPolicy.Validate(password);
    if (!pwOk)
    {
        throw new InvalidOperationException(pwErr);
    }

    builder.Services.AddEduCoreAllModules(builder.Configuration, includeWorkers: false, includeWebControllers: false);
    await using var bootHost = builder.Build();
    await using var bootScope = bootHost.Services.CreateAsyncScope();
    var idDb = bootScope.ServiceProvider.GetRequiredService<EduCore.Modules.Identity.Persistence.IdentityDbContext>();
    var hasher = bootScope.ServiceProvider.GetRequiredService<EduCore.BuildingBlocks.Application.Security.IPasswordHasher>();
    string normalized = email.Trim().ToUpperInvariant();
    if (!await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.AnyAsync(idDb.Users, u => u.NormalizedEmail == normalized))
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        idDb.Users.Add(new EduCore.Modules.Identity.Domain.User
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
            PlatformRoleCode = EduCore.BuildingBlocks.Abstractions.Security.RoleCodes.PlatformSuperAdmin,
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

builder.Host.UseEduCoreSerilog();

builder.WebHost.ConfigureKestrel(options =>
{
    options.AddServerHeader = false;
    options.Limits.MaxRequestBodySize = 10 * 1024 * 1024;
});

bool runWorkersInApi = builder.Configuration.GetValue<bool>("Outbox:Enabled");
bool persistDataProtectionKeys = builder.Configuration.GetValue("DataProtection:PersistInPostgres", defaultValue: true);
bool serveSpaFromWwwroot = builder.Configuration.GetValue<bool>("Spa:ServeFromWwwroot");

builder.Services.AddEduCoreOpenTelemetry(builder.Configuration);
builder.Services.AddEduCoreAllModules(builder.Configuration, includeWorkers: runWorkersInApi);

if (persistDataProtectionKeys)
{
    builder.Services.AddDataProtection()
        .SetApplicationName("EduCore");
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

builder.Services.AddEduCoreRateLimiting(builder.Environment);
builder.Services.AddEduCoreHealthChecks(builder.Configuration);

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

string[] allowedOrigins = (builder.Configuration["EDUCORE_CORS_ALLOWED_ORIGINS"] ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

builder.Services.AddCors(options =>
{
    options.AddPolicy("EduCoreWeb", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                .AllowAnyHeader()
                .AllowAnyMethod()
                .AllowCredentials()
                .WithExposedHeaders(CorrelationIdMiddleware.HeaderName);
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
app.UseCors("EduCoreWeb");
app.UseRateLimiter();
app.UseMiddleware<CsrfValidationMiddleware>();
app.UseMiddleware<SessionAuthenticationMiddleware>();
app.UseMiddleware<IdempotencyMiddleware>();

bool enableApiDocs = app.Environment.IsDevelopment() || builder.Configuration.GetValue<bool>("Swagger:Enabled");
if (enableApiDocs)
{
    app.MapOpenApi("/openapi/{documentName}.json").WithDocumentPerVersion();
    app.MapScalarApiReference("/scalar", o => o.WithTitle("EduCore API v1"));
    app.UseSwaggerUI(o =>
    {
        o.SwaggerEndpoint("/openapi/v1.json", "EduCore API v1");
        o.RoutePrefix = "swagger";
        o.DocumentTitle = "EduCore API v1 — Swagger UI";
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

app.MapEduCoreHealthChecks();
app.MapEduCoreEndpointsAndHubs();

if (serveSpaFromWwwroot && File.Exists(Path.Combine(app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot"), "index.html")))
{
    app.MapFallbackToFile("{*path:regex(^(?!api/|health|hubs/|openapi|scalar|swagger).*$)}", "index.html");
}

await app.RunAsync();

public partial class Program;

namespace EduCore.Api
{
    /// <summary>Unique host marker type for WebApplicationFactory without colliding with module Program types.</summary>
    public sealed class EduCoreApiEntryPoint;
}
