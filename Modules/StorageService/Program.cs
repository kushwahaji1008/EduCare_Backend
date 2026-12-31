using EduCare.BuildingBlocks.Infrastructure.Observability;
using EduCare.BuildingBlocks.Messaging;
using EduCare.BuildingBlocks.Observability;
using EduCare.BuildingBlocks.Persistence;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Storage;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration["EDUCARE_SERVICE_NAME"] ??= "educare-storage";
builder.Host.UseEduCareSerilog();
builder.Services.AddEduCareOpenTelemetry(builder.Configuration);
builder.Services.AddEduCareMessaging();
builder.Services.AddEduCareSecurity();
builder.Services.AddEduCarePersistence(builder.Configuration);
builder.Services.AddStorageService(builder.Configuration);

builder.Services.AddEduCareRateLimiting(builder.Environment);
builder.Services.AddEduCareHealthChecks(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddControllers(o => o.Filters.Add<EduCareHttpResultFilter>());

var app = builder.Build();
app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseSerilogRequestLogging();
app.UseRateLimiter();
app.MapEduCareHealthChecks();
app.MapControllers();
app.MapGet("/api/v1/storage/service-info", () => Results.Ok(new
{
    service = "StorageService",
    mode = "standalone",
    port = 5115,
    status = "running"
}));

await app.RunAsync();
