using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace Wonrich.Events.Tests;

/// <summary>
/// The relay's rules over SQLite: oldest first, one key in order, other keys not held up, retries
/// that wait longer each time, Poisoned at the limit or at once when rejected, rows kept.
/// </summary>
public sealed class OutboxRelayTests : IDisposable
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 12, 8, 0, 0, TimeSpan.Zero));
    private readonly RecordingBus _bus = new();
    private readonly ServiceProvider _services;
    private int _written;

    public OutboxRelayTests()
    {
        _connection.Open();
        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<TimeProvider>(_clock)
            .AddSingleton<IEventBus>(_bus)
            .AddDbContext<TestOutboxContext>(options => options.UseSqlite(_connection))
            .Configure<OutboxRelayOptions>(options =>
            {
                options.MaxRetries = 3;
                options.BatchSize = 5;
            })
            .AddOutboxRelay<TestOutboxContext, TestOutboxMessage>("test", "test")
            .BuildServiceProvider();

        using var scope = _services.CreateScope();
        scope.ServiceProvider.GetRequiredService<TestOutboxContext>().Database.EnsureCreated();
    }

    public void Dispose()
    {
        _services.Dispose();
        _connection.Dispose();
    }

    private IOutboxRelay Relay => _services.GetRequiredService<IOutboxRelay>();

    [Fact]
    public async Task Pending_events_are_delivered_oldest_first_and_kept_as_processed()
    {
        Write(("A1", "a"), ("B1", "b"), ("A2", "a"));

        Assert.Equal(3, await Relay.DeliverPendingAsync(CancellationToken.None));

        Assert.Equal(["A1", "B1", "A2"], _bus.Handed);
        Assert.All(Rows(), row =>
        {
            Assert.Equal(OutboxMessageStatus.Processed, row.Status);
            Assert.Equal(_clock.GetUtcNow().UtcDateTime, row.ProcessedAtUtc);
        });

        // Nothing is left to deliver, and nothing goes twice.
        Assert.Equal(0, await Relay.DeliverPendingAsync(CancellationToken.None));
        Assert.Equal(3, _bus.Attempts.Count);
    }

    [Fact]
    public async Task The_event_is_handed_over_with_its_key_headers_and_correlation_id()
    {
        Write(("A1", "a"));

        await Relay.DeliverPendingAsync(CancellationToken.None);

        var message = Assert.Single(_bus.Attempts);
        Assert.Equal(("test.events.v1", "a", "{}", "corr-A1"), (message.Topic, message.Key, message.Payload, message.CorrelationId));
        Assert.Equal("A1", message.Header("eventType"));
    }

    [Fact]
    public async Task A_failed_event_holds_back_the_later_events_with_its_key_but_not_other_keys()
    {
        Write(("A1", "a"), ("A2", "a"), ("B1", "b"));
        _bus.Outcome = message => message.EventType == "A1" ? DeliveryResult.Failure("lab: down") : DeliveryResult.Success;

        Assert.Equal(1, await Relay.DeliverPendingAsync(CancellationToken.None));

        Assert.Equal(["A1", "B1"], _bus.Handed);
        var rows = Rows();
        Assert.Equal((OutboxMessageStatus.Pending, 1, "lab: down"), (rows[0].Status, rows[0].RetryCount, rows[0].LastError));
        Assert.Equal((OutboxMessageStatus.Pending, 0), (rows[1].Status, rows[1].RetryCount));
        Assert.Equal(OutboxMessageStatus.Processed, rows[2].Status);
    }

    [Fact]
    public async Task A_failed_event_is_tried_again_once_its_wait_is_over_and_then_its_key_moves_on()
    {
        Write(("A1", "a"), ("A2", "a"));
        _bus.Outcome = _ => DeliveryResult.Failure("lab: down");
        await Relay.DeliverPendingAsync(CancellationToken.None);

        // Waiting: neither event of the key is handed over, however often the relay runs.
        _bus.Outcome = _ => DeliveryResult.Success;
        _clock.Advance(TimeSpan.FromSeconds(4));
        Assert.Equal(0, await Relay.DeliverPendingAsync(CancellationToken.None));
        Assert.Equal(["A1"], _bus.Handed);

        _clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(2, await Relay.DeliverPendingAsync(CancellationToken.None));

        Assert.Equal(["A1", "A1", "A2"], _bus.Handed);
        Assert.All(Rows(), row => Assert.Equal(OutboxMessageStatus.Processed, row.Status));
    }

    [Fact]
    public async Task Each_retry_waits_twice_as_long_and_the_last_failure_poisons_the_event()
    {
        Write(("A1", "a"), ("A2", "a"));
        _bus.Outcome = message => message.EventType == "A1" ? DeliveryResult.Failure("lab: down") : DeliveryResult.Success;

        await Relay.DeliverPendingAsync(CancellationToken.None);      // failure 1: next try in 5 s
        _clock.Advance(TimeSpan.FromSeconds(5));
        await Relay.DeliverPendingAsync(CancellationToken.None);      // failure 2: next try in 10 s
        _clock.Advance(TimeSpan.FromSeconds(9));
        await Relay.DeliverPendingAsync(CancellationToken.None);      // still waiting
        Assert.Equal(["A1", "A1"], _bus.Handed);

        _clock.Advance(TimeSpan.FromSeconds(1));
        await Relay.DeliverPendingAsync(CancellationToken.None);      // failure 3 of 3: Poisoned

        var poisoned = Rows()[0];
        Assert.Equal((OutboxMessageStatus.Poisoned, 3), (poisoned.Status, poisoned.RetryCount));
        Assert.Equal(_clock.GetUtcNow().UtcDateTime, poisoned.ProcessedAtUtc);

        // Given up on, it holds nothing back.
        Assert.Equal(1, await Relay.DeliverPendingAsync(CancellationToken.None));
        Assert.Equal(["A1", "A1", "A1", "A2"], _bus.Handed);
    }

    [Fact]
    public async Task A_rejected_event_is_poisoned_at_once()
    {
        Write(("A1", "a"), ("A2", "a"));
        _bus.Outcome = message => message.EventType == "A1"
            ? DeliveryResult.Failure("traceability rejected it: not JSON", rejected: true)
            : DeliveryResult.Success;

        await Relay.DeliverPendingAsync(CancellationToken.None);
        Assert.Equal((OutboxMessageStatus.Poisoned, 1), (Rows()[0].Status, Rows()[0].RetryCount));

        Assert.Equal(1, await Relay.DeliverPendingAsync(CancellationToken.None));
        Assert.Equal(["A1", "A2"], _bus.Handed);
    }

    [Fact]
    public async Task A_backlog_longer_than_a_batch_is_delivered_in_one_call()
    {
        Write([.. Enumerable.Range(1, 12).Select(i => ($"E{i}", $"key-{i}"))]);

        Assert.Equal(12, await Relay.DeliverPendingAsync(CancellationToken.None));

        Assert.Equal([.. Enumerable.Range(1, 12).Select(i => $"E{i}")], _bus.Handed);
    }

    private void Write(params (string EventType, string Key)[] events)
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TestOutboxContext>();
        foreach (var (eventType, key) in events)
        {
            db.OutboxMessages.Add(new TestOutboxMessage
            {
                Id = Guid.NewGuid(),
                Topic = "test.events.v1",
                Key = key,
                EventType = eventType,
                Payload = "{}",
                HeadersJson = $$"""{"eventType":"{{eventType}}","x-correlation-id":"corr-{{eventType}}"}""",
                // A millisecond apart, so oldest first is the order written.
                CreatedAtUtc = _clock.GetUtcNow().UtcDateTime.AddMilliseconds(++_written),
                CorrelationId = $"corr-{eventType}",
            });
        }

        db.SaveChanges();
    }

    private List<TestOutboxMessage> Rows()
    {
        using var scope = _services.CreateScope();
        return [.. scope.ServiceProvider.GetRequiredService<TestOutboxContext>().OutboxMessages.AsNoTracking()
            .OrderBy(row => row.CreatedAtUtc)];
    }
}
