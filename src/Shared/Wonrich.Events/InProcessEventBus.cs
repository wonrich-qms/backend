using Microsoft.Extensions.Logging;

namespace Wonrich.Events;

/// <summary>
/// Delivers an event to the subscribers in this process, in the order they were registered. One
/// subscriber failing does not stop the others: each is idempotent, so when the event is tried again
/// the ones that succeeded skip it. Every log line written meanwhile, the subscribers' included,
/// carries the event's correlation ID.
/// </summary>
public sealed class InProcessEventBus(IEnumerable<IEventSubscriber> subscribers, ILogger<InProcessEventBus> logger)
    : IEventBus
{
    private readonly IEventSubscriber[] _subscribers = [.. subscribers];

    public async Task<DeliveryResult> PublishAsync(EventMessage message, CancellationToken cancellationToken)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = message.CorrelationId,
            ["EventType"] = message.EventType,
            ["Topic"] = message.Topic,
        });

        List<string>? errors = null;
        var rejected = true;

        foreach (var subscriber in _subscribers)
        {
            if (!subscriber.Handles(message))
            {
                continue;
            }

            try
            {
                await subscriber.HandleAsync(message, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (EventRejectedException ex)
            {
                logger.LogError(ex, "{Subscriber} rejected {EventType} for {Key}", subscriber.Name, message.EventType, message.Key);
                (errors ??= []).Add($"{subscriber.Name} rejected it: {ex.Message}");
            }
            catch (Exception ex)
            {
                rejected = false;
                logger.LogWarning(ex, "{Subscriber} could not handle {EventType} for {Key}; it is tried again later",
                    subscriber.Name, message.EventType, message.Key);
                (errors ??= []).Add($"{subscriber.Name}: {ex.GetType().Name}: {ex.Message}");
            }
        }

        return errors is null ? DeliveryResult.Success : DeliveryResult.Failure(string.Join("; ", errors), rejected);
    }
}
