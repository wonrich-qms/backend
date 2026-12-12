using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TraceabilityService.Api.Infrastructure.Persistence;
using TraceabilityService.Application;
using TraceabilityService.Domain.Entities;
using Wonrich.MccIntake.Contracts.Queries;

namespace TraceabilityService.UnitTests;

/// <summary>
/// The upstream resolver (SCRUM-132), with the MCC and Intake module's queries stood in for by a
/// stub, time by a fake TimeProvider (nothing sleeps), and PostgreSQL by EF Core's in-memory database.
/// </summary>
public sealed class UpstreamResolverTests
{
    private const int MaxAttempts = 4;
    private const string BatchId = "262-FM-B";
    private const string Dispatch = "DN-20260919-02";
    private const string Reference = "WR-20260919-02";
    private const string Lookup = $"batches from {Dispatch}";
    private const string TraceOf = $"trace of {Reference}";

    private static readonly DateTimeOffset Start = new(2026, 9, 19, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTime Screened = new(2026, 9, 19, 8, 5, 0, DateTimeKind.Utc);
    private readonly FakeTime _time = new(Start);
    private readonly StubMcc _mcc = new();
    private readonly DbContextOptions<TraceabilityDbContext> _database = new DbContextOptionsBuilder<TraceabilityDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString())
        .Options;

    public UpstreamResolverTests()
    {
        // As the consumer leaves it: PendingRetry, due at once.
        using var db = new TraceabilityDbContext(_database);
        db.BatchRecords.Add(new BatchRecord
        {
            BatchId = BatchId,
            DispatchRef = Dispatch,
            ProductLine = "FM",
            Facility = "FACTORY-01",
            Status = BatchStatus.Processing,
            FirstEventAt = Start.UtcDateTime,
            LastEventAt = Start.UtcDateTime,
            UpstreamSnapshot = new UpstreamSnapshot
            {
                BatchId = BatchId,
                ResolutionStatus = ResolutionStatus.PendingRetry,
                NextAttemptAt = Start.UtcDateTime,
            },
        });
        db.SaveChanges();
    }

    [Fact]
    public async Task A_failing_lookup_is_retried_with_backoff_until_the_cap_then_given_up_as_unavailable()
    {
        // Nothing set up: every lookup fails, as when MCC and Intake's tables cannot be read.
        Assert.Equal(ResolutionAttempt.PendingRetry, await ResolveAsync());

        var snapshot = await SnapshotAsync();
        Assert.Equal((ResolutionStatus.PendingRetry, 1), (snapshot.ResolutionStatus, snapshot.AttemptCount));
        Assert.Equal(Start.UtcDateTime.AddSeconds(30), snapshot.NextAttemptAt);
        Assert.Contains("database is down", snapshot.FailureReason);

        // Not due a second before then: nothing is sent.
        _time.Now = Start.AddSeconds(29);
        Assert.Equal(ResolutionAttempt.Skipped, await ResolveAsync());
        Assert.Single(_mcc.Requests);

        // Attempts 2 and 3 wait twice as long each time.
        foreach (var (attempt, wait) in new[] { (2, 60), (3, 120) })
        {
            _time.Now = snapshot.NextAttemptAt!.Value;
            Assert.Equal(ResolutionAttempt.PendingRetry, await ResolveAsync());

            snapshot = await SnapshotAsync();
            Assert.Equal((ResolutionStatus.PendingRetry, attempt), (snapshot.ResolutionStatus, snapshot.AttemptCount));
            Assert.Equal(_time.Now.UtcDateTime.AddSeconds(wait), snapshot.NextAttemptAt);
        }

        // The fourth is the last allowed.
        _time.Now = snapshot.NextAttemptAt!.Value;
        Assert.Equal(ResolutionAttempt.Unavailable, await ResolveAsync());

        snapshot = await SnapshotAsync();
        Assert.Equal((ResolutionStatus.Unavailable, MaxAttempts), (snapshot.ResolutionStatus, snapshot.AttemptCount));
        Assert.Null(snapshot.NextAttemptAt);
        Assert.StartsWith("Retries ran out after 4 attempts. Last: MCC and Intake could not be read", snapshot.FailureReason);

        // Given up on: never asked again.
        _time.Now = Start.AddDays(1);
        Assert.Equal(ResolutionAttempt.Skipped, await ResolveAsync());
        Assert.Equal(MaxAttempts, _mcc.Requests.Count);
    }

    [Fact]
    public async Task A_batch_with_no_trace_is_unavailable_on_the_first_attempt_with_no_retry_scheduled()
    {
        _mcc.Batches[Dispatch] = [Intake()];
        _mcc.Traces[Reference] = null;

        Assert.Equal(ResolutionAttempt.Unavailable, await ResolveAsync());

        var snapshot = await SnapshotAsync();
        Assert.Equal((ResolutionStatus.Unavailable, 1), (snapshot.ResolutionStatus, snapshot.AttemptCount));
        Assert.Null(snapshot.NextAttemptAt);
        Assert.Null(snapshot.Payload);
        Assert.Contains(Reference, snapshot.FailureReason);

        _time.Now = Start.AddDays(1);
        Assert.Equal(ResolutionAttempt.Skipped, await ResolveAsync());
        Assert.Equal([Lookup, TraceOf], _mcc.Requests);
    }

    [Fact]
    public async Task Tanks_and_consignments_are_stored_in_exactly_the_order_the_service_sent_them()
    {
        // Deliberately in no order this service could arrive at itself: not by tank code,
        // reference, society, registration time or margin.
        var sent = new (string Tank, (string Reference, string Society, int Minute, decimal Margin)[] Consignments)[]
        {
            ("T2", [("CON-C", "VS045", 20, 0.3000m), ("CON-A", "VS009", 0, 0.0020m), ("CON-E", "VS101", 40, -1m)]),
            ("T1", [("CON-D", "VS014", -10, 0.1000m), ("CON-B", "VS022", 30, 0.0500m)]),
        };
        _mcc.Batches[Dispatch] = [Intake()];
        _mcc.Traces[Reference] = Trace([.. sent.Select(t => new TracedTankView(
            t.Tank, $"Tank {t.Tank}", 100m,
            [.. t.Consignments.Select(c => Consignment(c.Reference, c.Society, Screened.AddHours(-3).AddMinutes(c.Minute), c.Margin))],
            []))]);

        Assert.Equal(ResolutionAttempt.Resolved, await ResolveAsync());

        var stored = (await SnapshotAsync()).Payload!;
        using var payload = JsonDocument.Parse(stored);
        var storedOrder = payload.RootElement.GetProperty("tanks").EnumerateArray()
            .Select(t => (t.GetProperty("code").GetString(), string.Join(",", t.GetProperty("consignments").EnumerateArray()
                .Select(c => c.GetProperty("reference").GetString()))))
            .ToList();
        Assert.Equal([("T2", "CON-C,CON-A,CON-E"), ("T1", "CON-D,CON-B")], storedOrder);

        // And in the stored text itself, byte for byte in that sequence.
        var positions = new[] { "\"T2\"", "\"CON-C\"", "\"CON-A\"", "\"CON-E\"", "\"T1\"", "\"CON-D\"", "\"CON-B\"" }
            .Select(token => stored.IndexOf(token, StringComparison.Ordinal))
            .ToList();
        Assert.DoesNotContain(-1, positions);
        Assert.Equal(positions.Order(), positions);
    }

    private async Task<ResolutionAttempt> ResolveAsync()
    {
        await using var db = new TraceabilityDbContext(_database);
        var resolver = new UpstreamResolver(
            db,
            _mcc,
            Options.Create(new UpstreamResolutionOptions { MaxAttempts = MaxAttempts }),
            _time,
            NullLogger<UpstreamResolver>.Instance);
        return await resolver.ResolveAsync(BatchId, "corr-unit", CancellationToken.None);
    }

    private async Task<UpstreamSnapshot> SnapshotAsync()
    {
        await using var db = new TraceabilityDbContext(_database);
        return await db.UpstreamSnapshots.AsNoTracking().SingleAsync(s => s.BatchId == BatchId);
    }

    private static BatchView Intake() => new(
        Reference, Dispatch, new DateOnly(2026, 9, 19), new DateTime(2026, 9, 19, 13, 35, 0), 9.80m, "intake.officer", Screened);

    private static BatchTraceView Trace(IReadOnlyList<TracedTankView> tanks) => new(
        Reference, new DateOnly(2026, 9, 19), Screened, new DateTime(2026, 9, 19, 13, 35, 0), "intake.officer", Screened,
        Dispatch, "BWR-02", "N. Silva", new DateTime(2026, 9, 19, 11, 10, 0), "mcc.manager", Screened.AddHours(-2), 910m,
        tanks, [], []);

    private static TracedConsignmentView Consignment(string reference, string society, DateTime registered, decimal margin) => new(
        reference, society, $"Society {society}", ["C1"], 100m, 103m, registered.AddHours(5.5), "gate.officer", registered,
        registered.AddMinutes(15), "mcc.operator",
        new TracedQualityTestView(4.0m, 27.5m, 4.0m, 0m, "Normal", 27.8m, 8.6m, 12.6m, "Good", "72%", "Accepted", "gate.tester", registered,
            [new MeasureMargin("Snf", "8.6", "8.5", margin)]),
        margin, []);

    /// <summary>
    /// The MCC and Intake module's queries: what is set up is answered, a trace set to null is "no such
    /// batch", and anything else fails as a database that cannot be read would. Records every call.
    /// </summary>
    private sealed class StubMcc : IFactoryBatchQueries
    {
        public Dictionary<string, IReadOnlyList<BatchView>> Batches { get; } = [];

        public Dictionary<string, BatchTraceView?> Traces { get; } = [];

        public List<string> Requests { get; } = [];

        public Task<IReadOnlyList<BatchView>> FindByDispatchNoteAsync(string dispatchNoteReference, CancellationToken cancellationToken)
        {
            Requests.Add($"batches from {dispatchNoteReference}");
            return Batches.TryGetValue(dispatchNoteReference, out var batches)
                ? Task.FromResult(batches)
                : throw new InvalidOperationException("The MCC and Intake database is down.");
        }

        public Task<BatchTraceView?> TraceAsync(string batchReference, CancellationToken cancellationToken)
        {
            Requests.Add($"trace of {batchReference}");
            return Traces.TryGetValue(batchReference, out var trace)
                ? Task.FromResult(trace)
                : throw new InvalidOperationException("The MCC and Intake database is down.");
        }
    }

    private sealed class FakeTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
