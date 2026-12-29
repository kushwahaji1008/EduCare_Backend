using EduCore.BuildingBlocks.Application.Outbox;
using EduCore.BuildingBlocks.Infrastructure.Persistence.Outbox;
using EduCore.HostComposition.DomainIntegrationEventHandlers;
using EduCore.Modules.System.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EduCore.HostComposition.Workers;

public sealed class ScheduledJobsWorker(ILogger<ScheduledJobsWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("EduCore ScheduledJobsWorker started.");
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
            logger.LogDebug("ScheduledJobsWorker heartbeat.");
        }
    }
}

public static class WorkerRegistrationExtensions
{
    public static IServiceCollection AddEduCoreBackgroundWorkers(this IServiceCollection services)
    {
        services.AddScoped<IOutboxMessageHandler, ExamPublishedOutboxHandler>();
        services.AddScoped<IOutboxMessageHandler, PaymentPostedOutboxHandler>();
        services.AddScoped<IOutboxMessageHandler, NoticePublishedOutboxHandler>();
        services.AddScoped<IOutboxMessageHandler, WorkflowQueuedOutboxHandler>();

        services.AddHostedService<OutboxProcessor<FoundationDbContext>>();
        services.AddHostedService<ScheduledJobsWorker>();
        return services;
    }
}
