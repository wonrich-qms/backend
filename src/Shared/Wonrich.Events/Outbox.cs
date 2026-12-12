using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Wonrich.Events;

/// <summary>A module's outbox_messages for the host's administration (<see cref="IOutbox"/>).</summary>
public sealed class Outbox<TContext, TMessage>(string module, IServiceScopeFactory scopes) : IOutbox
    where TContext : DbContext
    where TMessage : class, IOutboxMessage
{
    // A list for a person to read; a longer one means something else is wrong.
    private const int MaxListed = 500;

    public string Module => module;

    public async Task<IReadOnlyList<PoisonedEvent>> ListPoisonedAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var rows = await Rows(scope)
            .AsNoTracking()
            .Where(row => row.Status == OutboxMessageStatus.Poisoned)
            .OrderByDescending(row => row.ProcessedAtUtc)
            .Take(MaxListed)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new PoisonedEvent(
            module,
            row.Id,
            row.Topic,
            row.Key,
            row.EventType,
            OutboxHeaders.Read(row.HeadersJson).GetValueOrDefault("eventId"),
            row.CorrelationId,
            row.RetryCount,
            row.LastError,
            row.CreatedAtUtc,
            row.ProcessedAtUtc,
            row.Payload))];
    }

    public async Task<bool> RequeueAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var row = await Rows(scope)
            .FirstOrDefaultAsync(row => row.Id == id && row.Status == OutboxMessageStatus.Poisoned, cancellationToken);
        if (row is null)
        {
            return false;
        }

        // LastError stays until the next attempt, so it still says what went wrong before.
        row.Status = OutboxMessageStatus.Pending;
        row.RetryCount = 0;
        row.ProcessedAtUtc = null;
        await scope.ServiceProvider.GetRequiredService<TContext>().SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<OutboxEventState?> FindAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        return await Rows(scope)
            .AsNoTracking()
            .Where(row => row.Id == id)
            .Select(row => new OutboxEventState(row.Status, row.RetryCount, row.LastError, row.ProcessedAtUtc))
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static DbSet<TMessage> Rows(AsyncServiceScope scope) =>
        scope.ServiceProvider.GetRequiredService<TContext>().Set<TMessage>();
}
