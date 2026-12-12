namespace Wonrich.Events;

/// <summary>
/// A module's handler for events another module publishes. Registered as a singleton; one that needs
/// a DbContext creates its own scope. It must be idempotent: an event is delivered at least once, and
/// is delivered again to every subscriber when any one of them fails.
/// </summary>
public interface IEventSubscriber
{
    /// <summary>Who handles the event, in logs and in the outbox row's LastError, e.g. traceability:StageEvents.</summary>
    string Name { get; }

    /// <summary>Whether this subscriber takes the event: its topic and, usually, its event type.</summary>
    bool Handles(EventMessage message);

    /// <summary>
    /// Applies the event. Throwing fails the delivery, and the event is tried again later. Throw
    /// <see cref="EventRejectedException"/> when no retry can help.
    /// </summary>
    Task HandleAsync(EventMessage message, CancellationToken cancellationToken);
}

/// <summary>
/// The subscriber can never handle this event, e.g. its body is not the contract's shape, so retrying
/// would only hold up the events behind it. The outbox row is marked Poisoned at once.
/// </summary>
public sealed class EventRejectedException(string message, Exception? innerException = null)
    : Exception(message, innerException);
