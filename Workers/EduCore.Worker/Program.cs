using EduCore.BuildingBlocks.Infrastructure.Observability;
using EduCore.BuildingBlocks.Persistence;
using EduCore.HostComposition;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);
builder.Configuration.ApplyEduCoreDatabaseConfiguration(builder.Configuration, builder.Environment.EnvironmentName);
builder.Services.AddEduCoreOpenTelemetry(builder.Configuration);
builder.Services.AddEduCoreAllModules(builder.Configuration, includeWorkers: true, includeWebControllers: false);

var host = builder.Build();
await host.RunAsync();
