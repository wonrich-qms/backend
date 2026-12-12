using Microsoft.Extensions.DependencyInjection.Extensions;
using Wonrich.Events;

namespace TraceabilityService.Infrastructure.Kafka;

public static class EventConsumerServiceCollectionExtensions
{
    /// <summary>
    /// Registers one consumer: its handlers (scoped, one per event type), an
    /// <see cref="EventProcessor"/> keyed by <see cref="KafkaConsumerOptions.Name"/>, and the
    /// subscriber the publishing module's outbox relay delivers the topic's events to, in the same
    /// process. Call once per topic.
    /// </summary>
    public static IServiceCollection AddEventConsumer(
        this IServiceCollection services, KafkaConsumerOptions options, Action<EventHandlerMap> configureHandlers)
    {
        var map = new EventHandlerMap();
        configureHandlers(map);

        foreach (var handlerType in map.Handlers.Values.Distinct())
        {
            services.TryAddScoped(handlerType);
        }

        services.TryAddScoped<IEventUnitOfWork, EfEventUnitOfWork>();
        services.TryAddScoped<AfterCommit>();
        services.TryAddSingleton<IDeadLetterPublisher, KafkaDeadLetterPublisher>();

        services.AddKeyedSingleton(options.Name, (provider, _) => new EventProcessor(
            options,
            map.Handlers,
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<IDeadLetterPublisher>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<EventProcessor>>()));

        services.AddSingleton<IEventSubscriber>(provider =>
            new EventProcessorSubscriber(provider.GetRequiredKeyedService<EventProcessor>(options.Name)));

        return services;
    }
}
