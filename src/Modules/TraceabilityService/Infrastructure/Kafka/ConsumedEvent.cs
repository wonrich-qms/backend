using System.Text;
using System.Text.Json;
using Confluent.Kafka;
using Wonrich.Events;

namespace TraceabilityService.Infrastructure.Kafka;

/// <summary>
/// One consumed event as the handlers see it. Every upstream outbox (MCC and Intake, SCRUM-141;
/// Processing, SCRUM-68; Quality Lab, SCRUM-24) sends the event type, event ID and correlation ID
/// as headers, and the event ID in the body too.
/// </summary>
/// <param name="EventType">The eventType header, e.g. BatchFailed or ProcessingCompletedEvent.</param>
/// <param name="Payload">The message value: the event as camelCase JSON.</param>
public sealed record ConsumedEvent(
    string Topic,
    int Partition,
    long Offset,
    string? Key,
    string? EventType,
    Guid EventId,
    string? CorrelationId,
    string Payload)
{
    public const string EventTypeHeader = "eventType";
    public const string EventIdHeader = "eventId";
    public const string CorrelationIdHeader = "x-correlation-id";

    /// <exception cref="InvalidEventException">No value, or no event ID anywhere.</exception>
    /// <exception cref="JsonException">The body is needed for the event ID and is not JSON.</exception>
    public static ConsumedEvent From(ConsumeResult<string, string> result)
    {
        var message = result.Message;
        return Create(
            result.Topic,
            result.Partition.Value,
            result.Offset.Value,
            message.Key,
            message.Value,
            Header(message.Headers, EventTypeHeader),
            Header(message.Headers, EventIdHeader),
            Header(message.Headers, CorrelationIdHeader));
    }

    /// <summary>
    /// An event delivered in the same process from another module's outbox. It has no partition or
    /// offset; the outbox row's event type and correlation ID stand in for missing headers.
    /// </summary>
    /// <exception cref="InvalidEventException">No event ID anywhere.</exception>
    /// <exception cref="JsonException">The body is needed for the event ID and is not JSON.</exception>
    public static ConsumedEvent From(EventMessage message) => Create(
        message.Topic,
        partition: 0,
        offset: -1,
        message.Key,
        message.Payload,
        message.Header(EventTypeHeader) ?? NullIfEmpty(message.EventType),
        message.Header(EventIdHeader),
        message.Header(CorrelationIdHeader) ?? NullIfEmpty(message.CorrelationId));

    private static ConsumedEvent Create(
        string topic, int partition, long offset, string? key, string? value,
        string? eventType, string? eventIdText, string? correlationId)
    {
        if (value is null)
        {
            throw new InvalidEventException("Message has no value.");
        }

        // The headers are the contract, but an older relay may have left one out; the body
        // carries the event ID always, and Quality Lab's carries the event type.
        if (eventType is null || eventIdText is null)
        {
            using var body = JsonDocument.Parse(value);
            eventType ??= Property(body, "eventType");
            eventIdText ??= Property(body, "eventId");
        }

        if (!Guid.TryParse(eventIdText, out var eventId))
        {
            throw new InvalidEventException("Message has no eventId header or body field, so duplicates cannot be detected.");
        }

        return new ConsumedEvent(topic, partition, offset, key, eventType, eventId, correlationId, value);
    }

    private static string? NullIfEmpty(string value) => string.IsNullOrEmpty(value) ? null : value;

    public static string? Header(Headers? headers, string key) =>
        headers is not null && headers.TryGetLastBytes(key, out var bytes) ? Encoding.UTF8.GetString(bytes) : null;

    private static string? Property(JsonDocument body, string name) =>
        body.RootElement.ValueKind == JsonValueKind.Object
        && body.RootElement.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}

/// <summary>
/// The message can never be handled, e.g. it has no value or no event ID, so it is
/// dead-lettered without retrying.
/// </summary>
public sealed class InvalidEventException(string message) : Exception(message);

/// <summary>
/// No handler is registered for the event's type on this consumer. Retried, in case the
/// handler is being deployed, then dead-lettered so it can be replayed once it exists.
/// </summary>
public sealed class UnsupportedEventTypeException(string? eventType, string topic)
    : Exception($"No handler for event type '{eventType ?? "(none)"}' on {topic}.")
{
    public string? EventType { get; } = eventType;
}
