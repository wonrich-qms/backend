using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Wonrich.Events;

public static class EventsServiceCollectionExtensions
{
    /// <summary>
    /// The host's side: the in-process bus and, unless Outbox:RelayEnabled is false, delivery right
    /// after every successful write plus the poll every Outbox:PollSeconds. Call once, from the host.
    /// </summary>
    public static IServiceCollection AddWonrichEvents(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OutboxRelayOptions>(configuration.GetSection(OutboxRelayOptions.SectionName));
        AddBus(services);

        if (configuration.GetValue($"{OutboxRelayOptions.SectionName}:{nameof(OutboxRelayOptions.RelayEnabled)}", true))
        {
            services.AddHostedService<OutboxDeliveryService>();
            services.Configure<MvcOptions>(options => options.Filters.Add<DeliverOutboxAfterWriteFilter>());
        }

        return services;
    }

    /// <summary>
    /// A publishing module's side: its outbox_messages table, in <paramref name="schema"/>, delivered
    /// by the host to the modules that subscribe, and open to the host's administration (<see cref="IOutbox"/>).
    /// </summary>
    public static IServiceCollection AddOutboxRelay<TContext, TMessage>(
        this IServiceCollection services, string module, string schema)
        where TContext : DbContext
        where TMessage : class, IOutboxMessage
    {
        AddBus(services);

        services.AddSingleton<IOutboxRelay>(provider => new OutboxRelay<TContext, TMessage>(
            module,
            schema,
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<IEventBus>(),
            provider.GetRequiredService<IOptions<OutboxRelayOptions>>(),
            provider.GetRequiredService<TimeProvider>(),
            provider.GetRequiredService<ILogger<OutboxRelay<TContext, TMessage>>>()));

        services.AddSingleton<IOutbox>(provider =>
            new Outbox<TContext, TMessage>(module, provider.GetRequiredService<IServiceScopeFactory>()));

        return services;
    }

    private static void AddBus(IServiceCollection services)
    {
        services.AddOptions();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IEventBus, InProcessEventBus>();
    }
}
