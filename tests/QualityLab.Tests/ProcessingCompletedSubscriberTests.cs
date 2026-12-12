using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using QualityLab.Api.Application.WorkQueue;
using QualityLab.Api.Domain.Entities;
using QualityLab.Api.Infrastructure.Persistence;
using Wonrich.Events;

namespace QualityLab.Tests;

/// <summary>
/// ProcessingCompleted → work queue (SCRUM-20 DoD 4), as Processing's outbox relay delivers it in
/// the same process.
/// </summary>
public sealed class ProcessingCompletedSubscriberTests : IDisposable
{
    private const string Payload = """
        {
            "eventId": "f47ac10b-58cc-4372-a567-0e02b2c3d479",
            "batchId": "265-FM-A",
            "dispatchNumber": "DSP-2026-0915-001",
            "completedAtUtc": "2026-09-15T14:30:00Z",
            "mixingTankCode": "MT-03",
            "sourceStoringTankCode": "ST-02"
        }
        """;

    private readonly ServiceProvider _services;
    private readonly ProcessingCompletedSubscriber _subscriber;

    public ProcessingCompletedSubscriberTests()
    {
        var databaseName = Guid.NewGuid().ToString();
        _services = new ServiceCollection()
            .AddDbContext<QualityLabDbContext>(options => options.UseInMemoryDatabase(databaseName))
            .BuildServiceProvider();
        _subscriber = new ProcessingCompletedSubscriber(
            _services.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System,
            NullLogger<ProcessingCompletedSubscriber>.Instance);
    }

    public void Dispose() => _services.Dispose();

    [Fact]
    public async Task A_completed_run_puts_its_batch_in_the_work_queue_awaiting_its_panel()
    {
        await _subscriber.HandleAsync(Completed("265-FM-A"), CancellationToken.None);

        var batch = Assert.Single(await WorkQueueAsync());
        Assert.Equal("265-FM-A", batch.BatchCode);
        Assert.Equal(ProductLine.FM, batch.ProductLine);
        Assert.Equal("DSP-2026-0915-001", batch.DispatchNumber);
        Assert.Equal("ST-02", batch.StoringTankCode);
        Assert.Equal(new DateTime(2026, 9, 15, 14, 30, 0, DateTimeKind.Utc), batch.CompletionTimeUtc);
        Assert.Equal(BatchStatus.AwaitingPanel, batch.Status);
    }

    [Fact]
    public async Task An_event_from_before_the_storing_tank_was_added_leaves_it_empty()
    {
        await _subscriber.HandleAsync(
            Completed("265-FM-A", payload: """{"batchId":"265-FM-A","mixingTankCode":"MT-03"}"""), CancellationToken.None);

        Assert.Null(Assert.Single(await WorkQueueAsync()).StoringTankCode);
    }

    [Fact]
    public async Task The_same_event_delivered_twice_queues_the_batch_once()
    {
        var completed = Completed("265-FM-A");

        await _subscriber.HandleAsync(completed, CancellationToken.None);
        await _subscriber.HandleAsync(completed, CancellationToken.None);

        Assert.Single(await WorkQueueAsync());
    }

    [Fact]
    public async Task A_payload_that_is_not_the_contract_is_rejected_and_queues_nothing()
    {
        await Assert.ThrowsAsync<EventRejectedException>(() =>
            _subscriber.HandleAsync(Completed("265-FM-A", payload: "{not json"), CancellationToken.None));

        Assert.Empty(await WorkQueueAsync());
    }

    [Fact]
    public void It_takes_only_processing_completed_events_from_the_stage_events_topic()
    {
        Assert.True(_subscriber.Handles(Completed("265-FM-A")));
        Assert.False(_subscriber.Handles(Completed("265-FM-A") with { Topic = "wonrich.processing.hold-events.v1" }));
        Assert.False(_subscriber.Handles(Completed("265-FM-A", eventType: "ProcessingStageRecordedEvent")));
    }

    private static EventMessage Completed(string batchCode, string payload = Payload, string eventType = "ProcessingCompletedEvent") =>
        new(ProcessingCompletedSubscriber.Topic, batchCode, eventType, payload,
            new Dictionary<string, string> { ["eventType"] = eventType, ["eventId"] = Guid.NewGuid().ToString() },
            CorrelationId: "test");

    private async Task<List<BatchWorkItem>> WorkQueueAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<QualityLabDbContext>().BatchWorkItems.AsNoTracking().ToListAsync();
    }
}
