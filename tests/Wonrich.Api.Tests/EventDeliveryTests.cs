using Wonrich.Events;
using LabBatchStatus = QualityLab.Api.Domain.Entities.BatchStatus;
using TraceBatchStatus = TraceabilityService.Domain.Entities.BatchStatus;

namespace Wonrich.Api.Tests;

/// <summary>
/// Events between the modules with no broker (Phase 3 done-when): Processing's events reach Quality
/// Lab and Traceability, and Quality Lab's reach Traceability, through each publisher's outbox and
/// the relays in the same process, against PostgreSQL.
/// </summary>
[Collection(HostCollection.Name)]
public sealed class EventDeliveryTests(WonrichApiFactory factory)
{
    [Fact]
    public async Task Completing_a_processing_run_queues_the_batch_for_the_lab_and_starts_its_trace()
    {
        var flow = new EventFlow(dayOfYear: 310);

        await flow.CompleteProcessingRunAsync(factory.Services);
        await EventFlow.DeliverAllAsync(factory.Services);

        var workItem = await flow.WorkItemAsync(factory.Services);
        Assert.NotNull(workItem);
        Assert.Equal(LabBatchStatus.AwaitingPanel, workItem.Status);
        Assert.Equal(EventFlow.StoringTank, workItem.StoringTankCode);

        var trace = await flow.TraceAsync(factory.Services);
        Assert.NotNull(trace);
        Assert.Equal(TraceBatchStatus.AwaitingLab, trace.Status);

        Assert.Equal([OutboxMessageStatus.Processed, OutboxMessageStatus.Processed], await flow.ProcessingOutboxAsync(factory.Services));
    }

    [Fact]
    public async Task A_lab_determination_reaches_the_traceability_timeline_within_seconds()
    {
        var flow = new EventFlow(dayOfYear: 311);
        await flow.CompleteProcessingRunAsync(factory.Services);
        await EventFlow.DeliverAllAsync(factory.Services);

        // Nothing delivers it here: the poll every 5 seconds does.
        await flow.ClearAsync(factory.Services);

        await EventFlow.EventuallyAsync(
            async () => (await flow.TraceAsync(factory.Services))?.Status == TraceBatchStatus.Cleared,
            "the batch cleared on its trace");
        Assert.Equal([OutboxMessageStatus.Processed], await flow.LabOutboxAsync(factory.Services));
    }
}
