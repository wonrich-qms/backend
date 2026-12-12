using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Wonrich.Events.Tests;

/// <summary>A module's outbox for the host's administration: the Poisoned events, and requeuing one.</summary>
public sealed class OutboxTests : IDisposable
{
    private static readonly DateTime Saved = new(2026, 12, 12, 8, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection = new("DataSource=:memory:");
    private readonly ServiceProvider _services;

    public OutboxTests()
    {
        _connection.Open();
        _services = new ServiceCollection()
            .AddLogging()
            .AddDbContext<TestOutboxContext>(options => options.UseSqlite(_connection))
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

    private IOutbox Outbox => _services.GetRequiredService<IOutbox>();

    [Fact]
    public async Task Only_poisoned_events_are_listed_most_recently_given_up_on_first()
    {
        var older = Write("A1", OutboxMessageStatus.Poisoned, failedMinutesLater: 10);
        Write("B1", OutboxMessageStatus.Processed);
        Write("C1", OutboxMessageStatus.Pending);
        var newer = Write("D1", OutboxMessageStatus.Poisoned, failedMinutesLater: 20);

        var poisoned = await Outbox.ListPoisonedAsync(CancellationToken.None);

        Assert.Equal([newer, older], poisoned.Select(e => e.Id).ToList());
        var first = poisoned[0];
        Assert.Equal(("test", "D1", "event-D1", 20, "lab: down"), (first.Module, first.EventType, first.EventId, first.Attempts, first.LastError));
    }

    [Fact]
    public async Task A_requeued_event_is_pending_again_with_its_attempts_reset()
    {
        var id = Write("A1", OutboxMessageStatus.Poisoned, failedMinutesLater: 10);

        Assert.True(await Outbox.RequeueAsync(id, CancellationToken.None));

        var state = await Outbox.FindAsync(id, CancellationToken.None);
        Assert.Equal(new OutboxEventState(OutboxMessageStatus.Pending, 0, "lab: down", null), state);
        Assert.Empty(await Outbox.ListPoisonedAsync(CancellationToken.None));
    }

    [Fact]
    public async Task Only_a_poisoned_event_can_be_requeued()
    {
        var processed = Write("B1", OutboxMessageStatus.Processed);

        Assert.False(await Outbox.RequeueAsync(processed, CancellationToken.None));
        Assert.False(await Outbox.RequeueAsync(Guid.NewGuid(), CancellationToken.None));
        Assert.Equal(OutboxMessageStatus.Processed, (await Outbox.FindAsync(processed, CancellationToken.None))!.Status);
    }

    private Guid Write(string eventType, string status, int failedMinutesLater = 0)
    {
        using var scope = _services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TestOutboxContext>();
        var poisoned = status == OutboxMessageStatus.Poisoned;
        var row = new TestOutboxMessage
        {
            Id = Guid.NewGuid(),
            Topic = "test.events.v1",
            Key = $"key-{eventType}",
            EventType = eventType,
            Payload = "{}",
            HeadersJson = $$"""{"eventType":"{{eventType}}","eventId":"event-{{eventType}}"}""",
            CreatedAtUtc = Saved,
            Status = status,
            RetryCount = poisoned ? 20 : 0,
            LastError = poisoned ? "lab: down" : null,
            ProcessedAtUtc = status == OutboxMessageStatus.Pending ? null : Saved.AddMinutes(failedMinutesLater),
            CorrelationId = "test",
        };
        db.OutboxMessages.Add(row);
        db.SaveChanges();
        return row.Id;
    }
}
