namespace Wonrich.Events;

/// <summary>
/// One event as a module's outbox stored it, handed to the other modules in the same process. The
/// names are the ones the events had on Kafka: the topic names the stream, the key orders it (events
/// with one key are delivered in the order they were written), and the headers carry eventType,
/// eventId and x-correlation-id.
/// </summary>
public sealed record EventMessage(
    string Topic,
    string Key,
    string EventType,
    string Payload,
    IReadOnlyDictionary<string, string> Headers,
    string CorrelationId)
{
    /// <summary>A header's value, or null when the event has none by that name.</summary>
    public string? Header(string name) => Headers.TryGetValue(name, out var value) ? value : null;
}
