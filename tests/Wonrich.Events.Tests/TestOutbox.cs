using Microsoft.EntityFrameworkCore;

namespace Wonrich.Events.Tests;

/// <summary>An outbox_messages table like each publishing module's, over SQLite.</summary>
public sealed class TestOutboxContext(DbContextOptions<TestOutboxContext> options) : DbContext(options)
{
    public DbSet<TestOutboxMessage> OutboxMessages => Set<TestOutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<TestOutboxMessage>().ToTable("outbox_messages");
}

public sealed class TestOutboxMessage : IOutboxMessage
{
    public Guid Id { get; set; }

    public string Topic { get; set; } = string.Empty;

    public string Key { get; set; } = string.Empty;

    public string EventType { get; set; } = string.Empty;

    public string Payload { get; set; } = string.Empty;

    public string HeadersJson { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? ProcessedAtUtc { get; set; }

    public int RetryCount { get; set; }

    public string? LastError { get; set; }

    public string Status { get; set; } = OutboxMessageStatus.Pending;

    public string CorrelationId { get; set; } = string.Empty;
}

/// <summary>The subscribers, as one: records every event it is handed and answers as told.</summary>
public sealed class RecordingBus : IEventBus
{
    public List<EventMessage> Attempts { get; } = [];

    public Func<EventMessage, DeliveryResult> Outcome { get; set; } = _ => DeliveryResult.Success;

    /// <summary>The event types handed over, in order.</summary>
    public List<string> Handed => [.. Attempts.Select(message => message.EventType)];

    public Task<DeliveryResult> PublishAsync(EventMessage message, CancellationToken cancellationToken)
    {
        Attempts.Add(message);
        return Task.FromResult(Outcome(message));
    }
}
