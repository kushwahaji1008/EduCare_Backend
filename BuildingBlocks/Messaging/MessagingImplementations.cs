using System.Threading.Channels;
using EduCare.BuildingBlocks.Abstractions.Cqrs;
using Microsoft.Extensions.DependencyInjection;

namespace EduCare.BuildingBlocks.Messaging;

public sealed class NativeCqrsDispatcher(IServiceProvider serviceProvider) : IDispatcher
{
    public async Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        Type handlerType = typeof(ICommandHandler<,>).MakeGenericType(command.GetType(), typeof(TResult));
        dynamic handler = serviceProvider.GetRequiredService(handlerType);
        return await handler.HandleAsync((dynamic)command, cancellationToken);
    }

    public async Task<TResult> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);
        Type handlerType = typeof(IQueryHandler<,>).MakeGenericType(query.GetType(), typeof(TResult));
        dynamic handler = serviceProvider.GetRequiredService(handlerType);
        return await handler.HandleAsync((dynamic)query, cancellationToken);
    }
}

public sealed class InProcessEventBus(IServiceScopeFactory scopeFactory) : IEventBus
{
    public async Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent
    {
        ArgumentNullException.ThrowIfNull(integrationEvent);
        using var scope = scopeFactory.CreateScope();
        var handlers = scope.ServiceProvider.GetServices<IIntegrationEventConsumer<TEvent>>();
        foreach (var handler in handlers)
        {
            await handler.HandleAsync(integrationEvent, cancellationToken);
        }
    }
}

/// <summary>
/// Lock-free bounded wakeup channel allowing API commits to nudge OutboxProcessor immediately
/// while preserving polling durability when running API and Worker in separate containers.
/// </summary>
public sealed class OutboxWakeupSignal : IOutboxWakeupSignal
{
    private readonly Channel<byte> _signal = Channel.CreateBounded<byte>(new BoundedChannelOptions(1)
    {
        FullMode = BoundedChannelFullMode.DropWrite,
        SingleReader = false,
        SingleWriter = false
    });

    public void Notify() => _signal.Writer.TryWrite(1);

    public async Task WaitAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(timeout);
        try
        {
            await _signal.Reader.ReadAsync(cts.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Normal poll timeout fallback
        }
    }
}

public static class MessagingServiceCollectionExtensions
{
    public static IServiceCollection AddEduCareMessaging(this IServiceCollection services)
    {
        services.AddScoped<IDispatcher, NativeCqrsDispatcher>();
        services.AddSingleton<IEventBus, InProcessEventBus>();
        services.AddSingleton<IOutboxWakeupSignal, OutboxWakeupSignal>();
        return services;
    }
}
