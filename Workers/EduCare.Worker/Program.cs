using EduCare.BuildingBlocks.Infrastructure.Observability;
using EduCare.BuildingBlocks.Persistence;
using EduCare.HostComposition;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);
builder.Configuration.ApplyEduCareDatabaseConfiguration(builder.Configuration, builder.Environment.EnvironmentName);
builder.Services.AddEduCareOpenTelemetry(builder.Configuration);
builder.Services.AddEduCareAllModules(builder.Configuration, includeWorkers: true, includeWebControllers: false);

var host = builder.Build();
await host.RunAsync();
