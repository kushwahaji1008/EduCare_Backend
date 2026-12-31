using EduCare.BuildingBlocks.Application.Outbox;
using EduCare.BuildingBlocks.Infrastructure.Persistence.Outbox;
using EduCare.HostComposition.DomainIntegrationEventHandlers;
using EduCare.Modules.System.Persistence;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace EduCare.HostComposition.Workers;

public sealed class ScheduledJobsWorker(ILogger<ScheduledJobsWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("EduCare ScheduledJobsWorker started.");
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.Delay(TimeSpan.FromMinutes(15), stoppingToken);
            logger.LogDebug("ScheduledJobsWorker heartbeat.");
        }
    }
}

public static class WorkerRegistrationExtensions
{
    public static IServiceCollection AddEduCareBackgroundWorkers(this IServiceCollection services)
    {
        services.AddScoped<IOutboxMessageHandler, ExamPublishedOutboxHandler>();
        services.AddScoped<IOutboxMessageHandler, PaymentPostedOutboxHandler>();
        services.AddScoped<IOutboxMessageHandler, NoticePublishedOutboxHandler>();
        services.AddScoped<IOutboxMessageHandler, WorkflowQueuedOutboxHandler>();
        services.AddScoped<IOutboxMessageHandler, AdmissionEnrolledOutboxHandler>();
        services.AddScoped<IOutboxMessageHandler, StudentAbsentNotificationHandler>();
        services.AddScoped<IOutboxMessageHandler, ExamResultsPublishedNotificationHandler>();
        services.AddScoped<IOutboxMessageHandler, AssignmentPublishedNotificationHandler>();
        services.AddScoped<IOutboxMessageHandler, FeeInvoiceGeneratedNotificationHandler>();
        services.AddScoped<IOutboxMessageHandler, FeeInvoiceGeneratedLegacyHandler>();
        services.AddScoped<IOutboxMessageHandler, EmployeeLeaveApprovedNotificationHandler>();
        services.AddScoped<IOutboxMessageHandler, PayrollExecutedNotificationHandler>();
        services.AddScoped<IOutboxMessageHandler, LibraryFineAssessedNotificationHandler>();
        services.AddScoped<IOutboxMessageHandler, TransportAssignedNotificationHandler>();
        services.AddScoped<IOutboxMessageHandler, HostelAllocatedNotificationHandler>();
        services.AddScoped<IOutboxMessageHandler, GatePassIssuedNotificationHandler>();

        services.AddHostedService<OutboxProcessor<FoundationDbContext>>();
        services.AddHostedService<PlatformLifecycleWorker>();
        services.AddHostedService<StoragePipelineWorker>();
        services.AddHostedService<NotificationOperationsWorker>();
        services.AddHostedService<AnalyticsOperationsWorker>();
        services.AddHostedService<ScheduledJobsWorker>();
        return services;
    }
}
