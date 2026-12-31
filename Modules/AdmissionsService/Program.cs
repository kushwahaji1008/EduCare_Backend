using EduCare.BuildingBlocks.Infrastructure.Observability;
using EduCare.BuildingBlocks.Messaging;
using EduCare.BuildingBlocks.Observability;
using EduCare.BuildingBlocks.Persistence;
using EduCare.BuildingBlocks.Security;
using EduCare.Modules.Crm;
using Serilog;

var builder = WebApplication.CreateBuilder(args);
builder.Configuration["EDUCARE_SERVICE_NAME"] ??= "educare-admissions";
builder.Host.UseEduCareSerilog();
builder.Services.AddEduCareOpenTelemetry(builder.Configuration);
builder.Services.AddEduCareMessaging();
builder.Services.AddEduCareSecurity();
builder.Services.AddEduCarePersistence(builder.Configuration);
builder.Services.AddCrmModule(builder.Configuration);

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
app.MapGet("/api/v1/admissions/service-info", () => Results.Ok(new
{
    service = "AdmissionsService",
    mode = "standalone",
    port = 5103,
    status = "running"
}));

await app.RunAsync();
