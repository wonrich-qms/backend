namespace Wonrich.Events;

/// <summary>Delivers one module's outbox. One per publishing module, registered with AddOutboxRelay.</summary>
public interface IOutboxRelay
{
    /// <summary>The module whose outbox this is, e.g. processing.</summary>
    string Module { get; }

    /// <summary>
    /// Delivers what is pending, oldest first, until nothing more can go now, one call at a time per
    /// module. Returns how many events were delivered.
    /// </summary>
    Task<int> DeliverPendingAsync(CancellationToken cancellationToken);
}
