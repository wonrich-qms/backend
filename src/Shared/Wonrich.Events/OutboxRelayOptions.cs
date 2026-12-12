namespace Wonrich.Events;

/// <summary>How the outboxes are delivered, bound from the "Outbox" section.</summary>
public sealed class OutboxRelayOptions
{
    public const string SectionName = "Outbox";

    /// <summary>When false nothing is delivered, after a write or by the poll. The MCC module's tests turn it off.</summary>
    public bool RelayEnabled { get; set; } = true;

    /// <summary>Failed deliveries before a row is Poisoned.</summary>
    public int MaxRetries { get; set; } = 20;

    /// <summary>Rows claimed per pass.</summary>
    public int BatchSize { get; set; } = 20;

    /// <summary>
    /// How often the poll runs, and how long a failed event waits before its first retry. Each later
    /// retry waits twice as long as the one before, up to <see cref="MaxRetryDelaySeconds"/>; with the
    /// defaults an event is Poisoned about 70 minutes after it first fails.
    /// </summary>
    public int PollSeconds { get; set; } = 5;

    public int MaxRetryDelaySeconds { get; set; } = 300;
}
