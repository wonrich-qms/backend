namespace Wonrich.MccIntake.Contracts.Queries;

/// <summary>
/// MCC and Intake's factory batches and their traces, for the other modules in the same process:
/// Traceability resolves a batch's upstream snapshot from them (SCRUM-132). The MCC and Intake
/// module implements it.
/// </summary>
public interface IFactoryBatchQueries
{
    /// <summary>The batches factory intake created from one dispatch note, newest first. Empty if none.</summary>
    Task<IReadOnlyList<BatchView>> FindByDispatchNoteAsync(string dispatchNoteReference, CancellationToken cancellationToken);

    /// <summary>The batch traced back to its tanks and consignments (SCRUM-12), or null when no batch has that reference.</summary>
    Task<BatchTraceView?> TraceAsync(string batchReference, CancellationToken cancellationToken);
}
