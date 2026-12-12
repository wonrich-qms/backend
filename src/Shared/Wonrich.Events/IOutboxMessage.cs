namespace Wonrich.Events;

/// <summary>
/// A row of a module's outbox_messages table: an event saved in the same transaction as the change it
/// describes, and delivered after the commit, so a rollback publishes nothing. Each publishing
/// module's OutboxMessage implements this, so one relay serves them all.
/// </summary>
public interface IOutboxMessage
{
    Guid Id { get; }

    string Topic { get; }

    /// <summary>Orders the stream: events with one key are delivered in the order they were written.</summary>
    string Key { get; }

    string EventType { get; }

    /// <summary>The event as camelCase JSON.</summary>
    string Payload { get; }

    /// <summary>The headers as a JSON object of strings: eventType, eventId, x-correlation-id and so on.</summary>
    string HeadersJson { get; }

    DateTime CreatedAtUtc { get; }

    /// <summary>When it was delivered, or given up on.</summary>
    DateTime? ProcessedAtUtc { get; set; }

    /// <summary>Failed deliveries so far.</summary>
    int RetryCount { get; set; }

    string? LastError { get; set; }

    /// <summary>One of <see cref="OutboxMessageStatus"/>.</summary>
    string Status { get; set; }

    string CorrelationId { get; }
}

/// <summary>The values of <see cref="IOutboxMessage.Status"/>.</summary>
public static class OutboxMessageStatus
{
    public const string Pending = "Pending";

    /// <summary>Delivered to every subscriber. Kept: the outbox is also the record of what happened.</summary>
    public const string Processed = "Processed";

    /// <summary>Failed MaxRetries times, or rejected. Left for a person to look at and never deleted.</summary>
    public const string Poisoned = "Poisoned";
}
