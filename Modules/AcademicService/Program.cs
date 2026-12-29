using EduCore.BuildingBlocks.Infrastructure.Observability;
using EduCore.BuildingBlocks.Messaging;
using EduCore.BuildingBlocks.Observability;
using EduCore.BuildingBlocks.Persistence;
using EduCore.BuildingBlocks.Security;
using EduCore.Modules.Academics;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration["EDUCORE_SERVICE_NAME"] ??= "educore-academic";
builder.Host.UseEduCoreSerilog();
builder.Services.AddEduCoreOpenTelemetry(builder.Configuration);
builder.Services.AddEduCoreMessaging();
builder.Services.AddEduCoreSecurity();
builder.Services.AddEduCorePersistence(builder.Configuration);
builder.Services.AddAcademicsModule(builder.Configuration);

builder.Services.AddEduCoreRateLimiting(builder.Environment);
builder.Services.AddEduCoreHealthChecks(builder.Configuration);
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddControllers(o => o.Filters.Add<EduCoreHttpResultFilter>());

var app = builder.Build();
app.UseExceptionHandler();
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseSerilogRequestLogging();
app.UseRateLimiter();
app.MapEduCoreHealthChecks();
app.MapControllers();
app.MapGet("/api/v1/academic/service-info", () => Results.Ok(new
{
    service = "AcademicService",
    mode = "standalone",
    port = 5106,
    status = "running"
}));

await app.RunAsync();
