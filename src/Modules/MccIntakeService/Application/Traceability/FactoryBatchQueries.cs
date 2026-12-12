using MccIntakeService.Application.Factory;
using Wonrich.MccIntake.Contracts.Queries;

namespace MccIntakeService.Application.Traceability;

/// <summary>
/// Factory batches and their traces for the other modules in the same process
/// (<see cref="IFactoryBatchQueries"/>): the same answers as GET api/factory/batches?dispatchNote=
/// and GET api/factory/batches/{reference}/trace.
/// </summary>
public sealed class FactoryBatchQueries(IFactoryIntakeService factory, IBatchTraceService trace) : IFactoryBatchQueries
{
    public Task<IReadOnlyList<BatchView>> FindByDispatchNoteAsync(string dispatchNoteReference, CancellationToken cancellationToken) =>
        factory.ListBatchesAsync(dispatchNoteReference: dispatchNoteReference, cancellationToken: cancellationToken);

    public Task<BatchTraceView?> TraceAsync(string batchReference, CancellationToken cancellationToken) =>
        trace.TraceAsync(batchReference, cancellationToken);
}
