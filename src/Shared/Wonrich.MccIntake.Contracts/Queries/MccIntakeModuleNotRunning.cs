namespace Wonrich.MccIntake.Contracts.Queries;

/// <summary>
/// Stands in for the MCC and Intake module in a host that does not run it, such as another module's
/// tests. Every call fails and says why; the MCC and Intake module replaces these registrations.
/// </summary>
public sealed class MccIntakeModuleNotRunning : IDispatchNoteQueries, IFactoryBatchQueries
{
    private const string Message = "The MCC and Intake module is not running in this host, so its data cannot be read.";

    public Task<DispatchNoteSummary?> FindAsync(string reference, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Message);

    public Task<IReadOnlyList<DispatchNoteSummary>> ListRecentAsync(int take, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Message);

    public Task<IReadOnlyList<BatchView>> FindByDispatchNoteAsync(string dispatchNoteReference, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Message);

    public Task<BatchTraceView?> TraceAsync(string batchReference, CancellationToken cancellationToken) =>
        throw new InvalidOperationException(Message);
}
