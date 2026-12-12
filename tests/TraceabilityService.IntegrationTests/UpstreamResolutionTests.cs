using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Wonrich.Auth.Authorization;
using TraceabilityService.Api.Infrastructure.Persistence;
using TraceabilityService.Application;
using TraceabilityService.Domain.Entities;
using TraceabilityService.Infrastructure.Kafka;
using Wonrich.MccIntake.Contracts.Queries;
using Wonrich.Processing.Contracts.Events;

namespace TraceabilityService.IntegrationTests;

/// <summary>
/// Upstream resolution end to end against real PostgreSQL (SCRUM-132): a Processing event through the
/// stage consumer's processor, the retry worker resolving the new batch's snapshot from the MCC
/// and Intake module, and the batch read back through GET /api/batches/{id}. The module's queries
/// are a recording stub, since this host runs Traceability alone. Each test runs its own app, with
/// the worker on, on the shared database, and removes what it wrote.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class UpstreamResolutionTests(TraceabilityApiFactory factory) : IAsyncLifetime
{
    private const string Facility = ProcessingEventApplier.DefaultFacility;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly StubMcc _stub = new();
    private WebApplicationFactory<Program> _app = null!;

    public Task InitializeAsync()
    {
        _app = factory.WithWebHostBuilder(web =>
        {
            web.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                // Only the attempt queued by the consumer, and the worker's first poll, run
                // during a test.
                ["Upstream:PollIntervalSeconds"] = "3600",
            }));
            // In place of the stand-in for a host without the MCC and Intake module, so the worker runs.
            web.ConfigureServices(services => services.Replace(ServiceDescriptor.Singleton<IFactoryBatchQueries>(_stub)));
        });

        // Starts the app, and with it the worker.
        _ = _app.Services;
        return Task.CompletedTask;
    }

    public async Task DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task A_multi_tank_batch_is_stored_whole_and_comes_back_through_the_batch_endpoint()
    {
        await using var test = new TestBatch(_app, dayOfYear: 301);
        _stub.Batches[test.Dispatch] = [test.Intake()];
        _stub.Traces[test.Reference] = test.Trace(
            new TracedTankView("T1", "Tank 1", 560m,
                [test.Consignment("CON-1", "VS009", 300m), test.Consignment("CON-2", "VS045", 260m)], []),
            new TracedTankView("T2", "Tank 2", 350m,
                [test.Consignment("CON-3", "VS014", 350m)], []));

        await test.StageAsync(test.Allocated());
        await test.WaitForSnapshotAsync(s => s.ResolutionStatus == ResolutionStatus.Resolved);

        using var batch = await test.GetAsync();
        var root = batch.RootElement;
        Assert.Equal(test.Reference, root.GetProperty("batchReference").GetString());
        Assert.Equal("Resolved", root.GetProperty("upstream").GetProperty("status").GetString());

        var links = root.GetProperty("links");
        Assert.Equal((test.Dispatch, 910m),
            (links.GetProperty("dispatch").GetProperty("reference").GetString(), links.GetProperty("dispatch").GetProperty("totalLitres").GetDecimal()));

        var tanks = links.GetProperty("tanks").EnumerateArray().Select(tank => (
            Code: tank.GetProperty("code").GetString(),
            Drawn: tank.GetProperty("quantityDrawnLitres").GetDecimal(),
            Consignments: string.Join(", ", tank.GetProperty("consignments").EnumerateArray().Select(c =>
                $"{c.GetProperty("reference").GetString()} {c.GetProperty("society").GetProperty("code").GetString()} {c.GetProperty("volumeLitres").GetDecimal()}"))))
            .ToList();
        Assert.Equal(
        [
            ("T1", 560m, $"{test.Suffix}-CON-1 VS009 300, {test.Suffix}-CON-2 VS045 260"),
            ("T2", 350m, $"{test.Suffix}-CON-3 VS014 350"),
        ], tanks);

        // The MCC section: one record per consignment and one for the dispatch.
        var mcc = Section(root, "Mcc");
        Assert.Equal("Recorded", mcc.GetProperty("state").GetString());
        Assert.Equal(4, mcc.GetProperty("records").GetArrayLength());
    }

    [Fact]
    public async Task A_batch_mcc_and_intake_cannot_trace_is_still_returned_marked_unavailable_with_its_gaps_named()
    {
        await using var test = new TestBatch(_app, dayOfYear: 302);
        _stub.Batches[test.Dispatch] = [test.Intake()];
        _stub.Traces[test.Reference] = null;

        await test.StageAsync(test.Allocated());
        await test.WaitForSnapshotAsync(s => s.ResolutionStatus == ResolutionStatus.Unavailable);

        using var batch = await test.GetAsync();
        var root = batch.RootElement;

        // Marked unavailable, saying why, rather than left without the fields.
        var upstream = root.GetProperty("upstream");
        Assert.Equal("Unavailable", upstream.GetProperty("status").GetString());
        Assert.Equal(1, upstream.GetProperty("attemptCount").GetInt32());
        Assert.Contains(test.Reference, upstream.GetProperty("failureReason").GetString());

        // MCC and Intake are named as gaps; what Processing reported is still there.
        Assert.Equal("NoDataReceived", Section(root, "Mcc").GetProperty("state").GetString());
        Assert.Equal("NoDataReceived", Section(root, "Intake").GetProperty("state").GetString());
        Assert.Equal("Recorded", Section(root, "Processing").GetProperty("state").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("links").ValueKind);
    }

    [Fact]
    public async Task Reading_a_resolved_batch_twice_asks_the_mcc_and_intake_module_nothing_more()
    {
        await using var test = new TestBatch(_app, dayOfYear: 303);
        _stub.Batches[test.Dispatch] = [test.Intake()];
        _stub.Traces[test.Reference] = test.Trace(
            new TracedTankView("T1", "Tank 1", 560m, [test.Consignment("CON-1", "VS009", 560m)], []));

        await test.StageAsync(test.Allocated());
        await test.WaitForSnapshotAsync(s => s.ResolutionStatus == ResolutionStatus.Resolved);

        (await test.GetAsync()).Dispose();
        (await test.GetAsync()).Dispose();

        // Resolving is the lookup by dispatch note, which gives the batch reference, and the one
        // trace. The two reads added nothing.
        Assert.Equal([$"batches from {test.Dispatch}", $"trace of {test.Reference}"], _stub.RequestsFor(test));
    }

    [Fact]
    public async Task With_mcc_and_intake_failing_the_event_is_stored_and_the_snapshot_left_pending()
    {
        // Nothing set up: every lookup fails, as when MCC and Intake's tables cannot be read.
        await using var test = new TestBatch(_app, dayOfYear: 304);
        var allocated = test.Allocated();

        Assert.Equal(EventOutcome.Handled, await test.StageAsync(allocated));
        var snapshot = await test.WaitForSnapshotAsync(s => s.FailureReason is not null);

        Assert.Equal((ResolutionStatus.PendingRetry, 1), (snapshot.ResolutionStatus, snapshot.AttemptCount));
        Assert.Contains("database is down", snapshot.FailureReason);
        Assert.True(snapshot.NextAttemptAt > snapshot.LastAttemptAt);
        Assert.NotEmpty(_stub.RequestsFor(test));

        // The event committed before the lookup: on the timeline, and recorded as processed.
        using (var scope = _app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TraceabilityDbContext>();
            Assert.Equal(["MilkAllocatedToMixingTank"],
                await db.TimelineEvents.Where(e => e.BatchId == test.BatchId).Select(e => e.EventType).ToListAsync());
            Assert.True(await db.ProcessedMessages.AnyAsync(m => m.SourceEventId == allocated.EventId));
        }

        using var batch = await test.GetAsync();
        Assert.Equal("PendingRetry", batch.RootElement.GetProperty("upstream").GetProperty("status").GetString());
        Assert.Equal("Recorded", Section(batch.RootElement, "Processing").GetProperty("state").GetString());
    }

    private static JsonElement Section(JsonElement batch, string checkpoint) =>
        batch.GetProperty("checkpoints").EnumerateArray().Single(s => s.GetProperty("checkpoint").GetString() == checkpoint);

    /// <summary>
    /// The MCC and Intake module's queries: what is set up is answered, a trace set to null is "no such
    /// batch", and anything else fails as a database that cannot be read would. Records every call;
    /// the worker calls from its own thread.
    /// </summary>
    private sealed class StubMcc : IFactoryBatchQueries
    {
        private readonly ConcurrentQueue<string> _requests = new();

        public ConcurrentDictionary<string, IReadOnlyList<BatchView>> Batches { get; } = new();

        public ConcurrentDictionary<string, BatchTraceView?> Traces { get; } = new();

        public List<string> RequestsFor(TestBatch test) =>
            [.. _requests.Where(request => request.EndsWith(test.Dispatch) || request.EndsWith(test.Reference))];

        public Task<IReadOnlyList<BatchView>> FindByDispatchNoteAsync(string dispatchNoteReference, CancellationToken cancellationToken)
        {
            _requests.Enqueue($"batches from {dispatchNoteReference}");
            return Batches.TryGetValue(dispatchNoteReference, out var batches)
                ? Task.FromResult(batches)
                : throw new InvalidOperationException("The MCC and Intake database is down.");
        }

        public Task<BatchTraceView?> TraceAsync(string batchReference, CancellationToken cancellationToken)
        {
            _requests.Enqueue($"trace of {batchReference}");
            return Traces.TryGetValue(batchReference, out var trace)
                ? Task.FromResult(trace)
                : throw new InvalidOperationException("The MCC and Intake database is down.");
        }
    }

    /// <summary>One batch from its own dispatch, on a production day of its own at the factory facility.</summary>
    private sealed class TestBatch(WebApplicationFactory<Program> app, int dayOfYear) : IAsyncDisposable
    {
        private readonly DateOnly _day = new DateOnly(2026, 1, 1).AddDays(dayOfYear - 1);

        public string Suffix { get; } = Guid.NewGuid().ToString("N")[..8];

        public string BatchId => $"{dayOfYear}-FM-{Suffix}";

        public string Dispatch => $"DN-TEST-{Suffix}";

        public string Reference => $"WR-TEST-{Suffix}";

        private DateTime Morning => _day.ToDateTime(new TimeOnly(3, 0), DateTimeKind.Utc);

        public MilkAllocatedToMixingTankEvent Allocated() => new()
        {
            BatchId = BatchId, BatchCode = BatchId, DispatchNumber = Dispatch, AllocatedAtUtc = Morning, AllocatedBy = "tech-1",
        };

        public async Task<EventOutcome> StageAsync(ProcessingEventBase processingEvent)
        {
            var processor = app.Services.GetRequiredKeyedService<EventProcessor>(ProcessingConsumers.StageEvents);
            return await processor.HandleOnceAsync(new ConsumedEvent(
                processor.Options.Topic, Partition: 0, Offset: 0, processingEvent.BatchId, processingEvent.GetType().Name,
                processingEvent.EventId, CorrelationId: $"test-{Suffix}",
                JsonSerializer.Serialize(processingEvent, processingEvent.GetType(), Json)));
        }

        // The worker runs beside the test, so wait for it rather than for a fixed time.
        public async Task<UpstreamSnapshot> WaitForSnapshotAsync(Func<UpstreamSnapshot, bool> done)
        {
            var deadline = DateTime.UtcNow.AddSeconds(30);
            while (true)
            {
                using (var scope = app.Services.CreateScope())
                {
                    var db = scope.ServiceProvider.GetRequiredService<TraceabilityDbContext>();
                    var snapshot = await db.UpstreamSnapshots.AsNoTracking().SingleOrDefaultAsync(s => s.BatchId == BatchId);
                    if (snapshot is not null && done(snapshot))
                    {
                        return snapshot;
                    }

                    if (DateTime.UtcNow > deadline)
                    {
                        Assert.Fail($"Snapshot for {BatchId} did not get there in 30s; last seen: "
                            + (snapshot is null ? "none" : $"{snapshot.ResolutionStatus}, {snapshot.AttemptCount} attempt(s), {snapshot.FailureReason}"));
                    }
                }

                await Task.Delay(100);
            }
        }

        public async Task<JsonDocument> GetAsync()
        {
            var client = app.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
                "Bearer", TestTokens.Create(role: WonrichRoles.QualityControlOfficer));

            var response = await client.GetAsync($"/api/batches/{BatchId}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        }

        public BatchView Intake() => new(
            Reference, Dispatch, _day, Morning.AddHours(5.5), 9.80m, "intake.officer", Morning.AddMinutes(-30));

        public BatchTraceView Trace(params TracedTankView[] tanks) => new(
            Reference, _day, Morning.AddMinutes(-30), Morning.AddHours(5), "intake.officer", Morning.AddMinutes(-30),
            Dispatch, "BWR-02", "N. Silva", Morning.AddHours(3), "mcc.manager", Morning.AddHours(-2.5), 910m,
            tanks, [], []);

        public TracedConsignmentView Consignment(string reference, string society, decimal litres) => new(
            $"{Suffix}-{reference}", society, $"Society {society}", ["C1"], litres, litres * 1.03m, Morning.AddHours(1),
            "gate.officer", Morning.AddHours(-4.5), Morning.AddHours(-4), "mcc.operator", null, MeasureMargin.Unknown,
            ["No gate quality test is recorded for this consignment."]);

        public async ValueTask DisposeAsync()
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TraceabilityDbContext>();

            var eventIds = await db.TimelineEvents.Where(e => e.BatchId == BatchId).Select(e => e.SourceEventId).ToListAsync();
            await db.ProcessedMessages.Where(m => eventIds.Contains(m.SourceEventId)).ExecuteDeleteAsync();

            // Cascades to the timeline and the snapshot.
            await db.BatchRecords.Where(b => b.BatchId == BatchId).ExecuteDeleteAsync();
            await db.DailyQualityAggregates.Where(a => a.Facility == Facility && a.Date == _day).ExecuteDeleteAsync();
            await db.DailyReasonCodeAggregates.Where(a => a.Facility == Facility && a.Date == _day).ExecuteDeleteAsync();
        }
    }
}
