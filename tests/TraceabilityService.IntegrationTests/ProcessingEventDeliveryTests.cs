using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wonrich.Events;
using Wonrich.Processing.Contracts.Events;
using TraceabilityService.Api.Infrastructure.Persistence;
using TraceabilityService.Application;
using TraceabilityService.Domain.Entities;

namespace TraceabilityService.IntegrationTests;

/// <summary>
/// The Processing consumers end to end in one process (SCRUM-130 Definition of Done, without a
/// broker): events published on the host's bus as Processing's outbox relay hands them over, taken
/// by the stage and hold subscribers, and applied to PostgreSQL. Each test uses a production day of
/// its own, so its aggregate rows are its alone, and removes what it wrote: the dashboard tests in
/// this collection read the whole database.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class ProcessingEventDeliveryTests(TraceabilityApiFactory factory)
{
    private const string StageTopic = "wonrich.processing.stage-events.v1";
    private const string HoldTopic = "wonrich.processing.hold-events.v1";
    private const string Facility = ProcessingEventApplier.DefaultFacility;

    // As Processing's OutboxWriter serialises its events.
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private IEventBus Bus => factory.Services.GetRequiredService<IEventBus>();

    [Fact]
    public async Task The_five_events_build_the_timeline_in_order_with_the_right_status_and_aggregates()
    {
        await using var batch = new TestBatch(factory, dayOfYear: 201);

        // Across both topics, so the stage and hold subscribers handle them side by side.
        await PublishAsync(StageTopic, batch.Allocated(0));
        await PublishAsync(StageTopic, batch.Stage(30, deviating: true));
        await PublishAsync(HoldTopic, batch.Raised("H1", 40));
        await PublishAsync(HoldTopic, batch.Resolved("H1", 50));
        await PublishAsync(StageTopic, batch.Completed(90));

        var state = (await ReadAsync(batch))!;
        Assert.Equal(
            ["MilkAllocatedToMixingTank", "ProcessingStageRecorded", "ProcessingHoldRaised", "ProcessingHoldResolved", "ProcessingCompleted"],
            state.Timeline);
        Assert.Equal(BatchStatus.AwaitingLab, state.Batch.Status);
        Assert.Equal((Batches: 1, Pending: 1, OnHold: 0, Deviations: 2, Processing: 2), state.Counts);
        Assert.Equal(new Dictionary<string, int> { ["Unspecified"] = 2 }, state.Reasons);
    }

    [Fact]
    public async Task A_malformed_event_is_rejected_and_the_next_event_is_still_applied()
    {
        await using var batch = new TestBatch(factory, dayOfYear: 202);
        var allocated = batch.Allocated(0);

        var rejected = await Bus.PublishAsync(Message(StageTopic, allocated, payload: "{not json"), CancellationToken.None);

        Assert.False(rejected.Delivered);
        Assert.True(rejected.Rejected);
        Assert.Contains("traceability:StageEvents", rejected.Error);
        Assert.Null(await ReadAsync(batch));

        await PublishAsync(StageTopic, batch.Allocated(0));

        Assert.Equal(["MilkAllocatedToMixingTank"], (await ReadAsync(batch))!.Timeline);
    }

    [Fact]
    public async Task Delivering_every_event_again_adds_no_rows_and_moves_no_counts()
    {
        await using var batch = new TestBatch(factory, dayOfYear: 203);
        (string Topic, ProcessingEventBase Event)[] events =
        [
            (StageTopic, batch.Allocated(0)),
            (HoldTopic, batch.Raised("H1", 40)),
            (StageTopic, batch.Completed(90)),
        ];
        foreach (var (topic, processingEvent) in events)
        {
            await PublishAsync(topic, processingEvent);
        }
        var before = await TotalsAsync(batch);

        // At least once: a relay that stopped before recording its pass delivers the same events again.
        foreach (var (topic, processingEvent) in events)
        {
            await PublishAsync(topic, processingEvent);
        }

        Assert.Equal(before, await TotalsAsync(batch));
        Assert.Equal(BatchStatus.OnHold, (await ReadAsync(batch))!.Batch.Status);
    }

    [Fact]
    public async Task An_event_type_with_no_handler_is_not_traceabilitys_to_fail()
    {
        await using var batch = new TestBatch(factory, dayOfYear: 204);
        var message = Message(StageTopic, batch.Allocated(0)) with
        {
            EventType = "ProcessingStageStartedEvent",
            Headers = new Dictionary<string, string> { ["eventType"] = "ProcessingStageStartedEvent", ["eventId"] = Guid.NewGuid().ToString() },
        };

        var result = await Bus.PublishAsync(message, CancellationToken.None);

        Assert.True(result.Delivered);
        Assert.Null(await ReadAsync(batch));
    }

    private async Task PublishAsync(string topic, ProcessingEventBase processingEvent)
    {
        var result = await Bus.PublishAsync(Message(topic, processingEvent), CancellationToken.None);
        Assert.True(result.Delivered, result.Error);
    }

    // As Processing's OutboxWriter stores the event and its outbox relay hands it over.
    private static EventMessage Message(string topic, ProcessingEventBase processingEvent, string? payload = null)
    {
        var eventType = processingEvent.GetType().Name;
        var correlationId = Guid.NewGuid().ToString("N");
        return new EventMessage(
            topic,
            processingEvent.BatchId,
            eventType,
            payload ?? JsonSerializer.Serialize(processingEvent, processingEvent.GetType(), Json),
            new Dictionary<string, string>
            {
                ["x-correlation-id"] = correlationId,
                ["eventId"] = processingEvent.EventId.ToString(),
                ["eventType"] = eventType,
            },
            correlationId);
    }

    private sealed record State(
        BatchRecord Batch,
        List<string> Timeline,
        (int Batches, int Pending, int OnHold, int Deviations, int Processing) Counts,
        Dictionary<string, int> Reasons);

    private async Task<State?> ReadAsync(TestBatch batch)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TraceabilityDbContext>();

        var record = await db.BatchRecords.AsNoTracking().SingleOrDefaultAsync(b => b.BatchId == batch.BatchId);
        var counts = await db.DailyQualityAggregates.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Facility == Facility && a.Date == batch.Day && a.ProductLine == "FM");
        if (record is null || counts is null)
        {
            return null;
        }

        return new State(
            record,
            await db.TimelineEvents.AsNoTracking().Where(e => e.BatchId == batch.BatchId)
                .OrderBy(e => e.OccurredAt).Select(e => e.EventType).ToListAsync(),
            (counts.BatchCount, counts.PendingCount, counts.OnHoldCount, counts.DeviationCount, counts.ProcessingDeviationCount),
            await db.DailyReasonCodeAggregates.AsNoTracking()
                .Where(a => a.Facility == Facility && a.Date == batch.Day && a.ProductLine == "FM")
                .ToDictionaryAsync(a => a.ReasonCode, a => a.DeviationCount));
    }

    // Row counts across the database, plus the batch's own state, as one comparable value.
    private async Task<string> TotalsAsync(TestBatch batch)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TraceabilityDbContext>();
        var state = await ReadAsync(batch);
        return string.Join(" | ",
            $"batches={await db.BatchRecords.CountAsync()}",
            $"timeline={await db.TimelineEvents.CountAsync()}",
            $"deviations={await db.DeviationRecords.CountAsync()}",
            $"processed={await db.ProcessedMessages.CountAsync()}",
            $"pending={await db.PendingDispatchEvents.CountAsync()}",
            $"status={state!.Batch.Status}",
            $"counts={state.Counts}",
            $"reasons={string.Join(",", state.Reasons.OrderBy(r => r.Key).Select(r => $"{r.Key}:{r.Value}"))}");
    }

    /// <summary>
    /// One batch on a production day of its own, and its events. Disposing it removes the batch, its
    /// processed events, anything kept for its dispatch, and the day's aggregate rows.
    /// </summary>
    private sealed class TestBatch(TraceabilityApiFactory factory, int dayOfYear) : IAsyncDisposable
    {
        private readonly string _suffix = Guid.NewGuid().ToString("N")[..8];

        public DateOnly Day { get; } = new DateOnly(2026, 1, 1).AddDays(dayOfYear - 1);
        public string BatchId => $"{dayOfYear}-FM-{_suffix}";
        private string Dispatch => $"DN-BUS-{_suffix}";

        private DateTime At(int minutes) => Day.ToDateTime(new TimeOnly(3, 0), DateTimeKind.Utc).AddMinutes(minutes);

        public MilkAllocatedToMixingTankEvent Allocated(int minutes) => new()
        {
            BatchId = BatchId, BatchCode = BatchId, DispatchNumber = Dispatch, AllocatedAtUtc = At(minutes), AllocatedBy = "tech-1",
        };

        public ProcessingStageRecordedEvent Stage(int minutes, bool deviating) => new()
        {
            BatchId = BatchId, DispatchNumber = Dispatch, StageType = "Pasteuriser", StartTimeUtc = At(minutes),
            EndTemperatureC = deviating ? 70.50m : 73.00m, RecordedBy = "tech-2", IsDeviation = deviating,
        };

        public ProcessingCompletedEvent Completed(int minutes) => new()
        {
            BatchId = BatchId, DispatchNumber = Dispatch, CompletedAtUtc = At(minutes), CompletedBy = "tech-3",
        };

        public ProcessingHoldRaisedEvent Raised(string holdId, int minutes) => new()
        {
            BatchId = BatchId, DispatchNumber = Dispatch, HoldId = holdId, IsDeviation = true, RaisedAtUtc = At(minutes),
            RaisedBy = "qa-1", Reason = "Failed: FatPercent 2.8 < 3.0 min", FailedParameter = "FatPercent", FailedValue = "2.8 < 3.0 min",
        };

        public ProcessingHoldResolvedEvent Resolved(string holdId, int minutes) => new()
        {
            BatchId = BatchId, DispatchNumber = Dispatch, HoldId = holdId, RaisedAtUtc = At(minutes - 10),
            ResolvedAtUtc = At(minutes), ResolvedBy = "qa-2", Reason = "Previous hold", Resolution = "Released",
        };

        public async ValueTask DisposeAsync()
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TraceabilityDbContext>();

            var eventIds = await db.TimelineEvents.Where(e => e.BatchId == BatchId).Select(e => e.SourceEventId).ToListAsync();
            eventIds.AddRange(await db.PendingDispatchEvents.Where(p => p.DispatchNumber == Dispatch).Select(p => p.SourceEventId).ToListAsync());
            await db.ProcessedMessages.Where(m => eventIds.Contains(m.SourceEventId)).ExecuteDeleteAsync();
            await db.PendingDispatchEvents.Where(p => p.DispatchNumber == Dispatch).ExecuteDeleteAsync();

            // Cascades to the timeline and deviations.
            await db.BatchRecords.Where(b => b.BatchId == BatchId).ExecuteDeleteAsync();
            await db.DailyQualityAggregates.Where(a => a.Facility == Facility && a.Date == Day).ExecuteDeleteAsync();
            await db.DailyReasonCodeAggregates.Where(a => a.Facility == Facility && a.Date == Day).ExecuteDeleteAsync();
        }
    }
}
