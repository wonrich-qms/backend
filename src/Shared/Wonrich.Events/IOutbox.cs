namespace Wonrich.Events;

/// <summary>
/// One module's outbox_messages, for the host's administration: the events that could not be
/// delivered, and putting one back in the queue. One per publishing module, registered with AddOutboxRelay.
/// </summary>
public interface IOutbox
{
    /// <summary>The module whose outbox this is, e.g. processing.</summary>
    string Module { get; }

    /// <summary>The Poisoned events, most recently given up on first.</summary>
    Task<IReadOnlyList<PoisonedEvent>> ListPoisonedAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Puts a Poisoned event back as Pending with its attempts reset, so it is delivered again.
    /// False when there is no Poisoned event with that ID.
    /// </summary>
    Task<bool> RequeueAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Where one event stands, or null when there is no event with that ID.</summary>
    Task<OutboxEventState?> FindAsync(Guid id, CancellationToken cancellationToken);
}

/// <summary>An event its subscribers could not take, kept in its module's outbox for a person to look at.</summary>
/// <param name="Module">The module that published it.</param>
/// <param name="Id">The outbox row's ID, which requeuing takes.</param>
/// <param name="Topic">The stream it was published on.</param>
/// <param name="Key">What orders it, e.g. a batch code.</param>
/// <param name="EventType">The event's type, e.g. ProcessingCompletedEvent.</param>
/// <param name="EventId">The event's own ID, from its headers, if it has one.</param>
/// <param name="CorrelationId">The request it came from.</param>
/// <param name="Attempts">Failed deliveries.</param>
/// <param name="LastError">Which subscribers failed last, and why.</param>
/// <param name="CreatedAtUtc">When it was saved.</param>
/// <param name="FailedAtUtc">When it was given up on.</param>
/// <param name="Payload">The event as camelCase JSON.</param>
public sealed record PoisonedEvent(
    string Module,
    Guid Id,
    string Topic,
    string Key,
    string EventType,
    string? EventId,
    string CorrelationId,
    int Attempts,
    string? LastError,
    DateTime CreatedAtUtc,
    DateTime? FailedAtUtc,
    string Payload);

/// <summary>Where one outbox event stands.</summary>
/// <param name="Status">One of <see cref="OutboxMessageStatus"/>.</param>
/// <param name="Attempts">Failed deliveries since it was saved or last requeued.</param>
/// <param name="LastError">Which subscribers failed last, and why.</param>
/// <param name="ProcessedAtUtc">When it was delivered, or given up on.</param>
public sealed record OutboxEventState(string Status, int Attempts, string? LastError, DateTime? ProcessedAtUtc);
