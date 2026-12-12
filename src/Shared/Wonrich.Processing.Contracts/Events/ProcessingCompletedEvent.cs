namespace Wonrich.Processing.Contracts.Events;

/// <summary>
/// ProcessingCompleted published when a run closes (Cooling ended)
/// Topic: wonrich.processing.stage-events.v1
/// Key: batchId
/// </summary>
public sealed record ProcessingCompletedEvent : ProcessingEventBase
{
    public string MixingTankId { get; init; } = string.Empty;
    public string MixingTankCode { get; init; } = string.Empty;

    /// <summary>
    /// The storing tank the batch's milk was drawn from, from its allocation to the mixing tank.
    /// Quality Lab shows it on the batch's work item. Empty in events written before it was added.
    /// </summary>
    public string SourceStoringTankCode { get; init; } = string.Empty;
    public DateTime CompletedAtUtc { get; init; }
    public int TotalDurationMinutes { get; init; }
    public bool HasDeviation { get; init; } // true if any stage had deviation
    public string CompletedBy { get; init; } = string.Empty;
}
