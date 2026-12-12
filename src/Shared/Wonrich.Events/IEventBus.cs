namespace Wonrich.Events;

/// <summary>Hands an event to the modules that subscribe to it.</summary>
public interface IEventBus
{
    /// <summary>Hands the event to every subscriber that handles it, one after another.</summary>
    Task<DeliveryResult> PublishAsync(EventMessage message, CancellationToken cancellationToken);
}

/// <summary>How one delivery went.</summary>
/// <param name="Delivered">Every subscriber that handles the event did so. True too when none handles it.</param>
/// <param name="Rejected">It failed, and every subscriber that failed rejected it, so no retry can help.</param>
/// <param name="Error">Which subscribers failed and why, for the outbox row's LastError.</param>
public readonly record struct DeliveryResult(bool Delivered, bool Rejected, string? Error)
{
    public static DeliveryResult Success { get; } = new(true, false, null);

    public static DeliveryResult Failure(string error, bool rejected = false) => new(false, rejected, error);
}
