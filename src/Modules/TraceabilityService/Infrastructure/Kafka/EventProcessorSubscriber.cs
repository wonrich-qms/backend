using Wonrich.Events;

namespace TraceabilityService.Infrastructure.Kafka;

/// <summary>
/// One consumer's events, delivered in the same process by the publishing module's outbox relay,
/// through its <see cref="EventProcessor"/>: the duplicate check, the handler and the
/// processed_messages row in one transaction. An event type the consumer has no handler for is not
/// its to take. An event that can never be handled, e.g. a body that is not the contract's shape,
/// is rejected, so it is Poisoned in the publisher's outbox at once rather than holding up the
/// batch's later events.
/// </summary>
public sealed class EventProcessorSubscriber(EventProcessor processor) : IEventSubscriber
{
    public string Name => $"traceability:{processor.Options.Name}";

    public bool Handles(EventMessage message) =>
        string.Equals(message.Topic, processor.Options.Topic, StringComparison.Ordinal)
        && processor.HandlesEventType(message.Header(ConsumedEvent.EventTypeHeader) ?? message.EventType);

    public async Task HandleAsync(EventMessage message, CancellationToken cancellationToken)
    {
        try
        {
            await processor.HandleOnceAsync(ConsumedEvent.From(message), cancellationToken);
        }
        catch (Exception ex) when (EventProcessor.CanNeverSucceed(ex))
        {
            throw new EventRejectedException($"{ex.GetType().Name}: {ex.Message}", ex);
        }
    }
}
