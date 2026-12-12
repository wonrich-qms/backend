using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Wonrich.Events;

/// <summary>
/// Delivers one module's outbox_messages to the subscribers in this process: SCRUM-68's relay, with
/// the in-process bus in place of Kafka.
/// <list type="bullet">
/// <item>On PostgreSQL rows are claimed with SELECT ... FOR UPDATE SKIP LOCKED, in one transaction with
/// their new status. A stop part-way rolls it back, the rows stay Pending, and they are delivered
/// again: at least once, so subscribers skip duplicates.</item>
/// <item>Events with one key go in order: when one fails, the later ones with its key wait for it.
/// Other keys carry on.</item>
/// <item>A failed event is tried again after PollSeconds, then twice as long each time up to
/// MaxRetryDelaySeconds. It is Poisoned after MaxRetries failures, or at once when rejected.</item>
/// <item>Delivered rows are kept, as Processed.</item>
/// </list>
/// The retry times are kept in memory, so after a restart every pending event is tried at once.
/// </summary>
public sealed class OutboxRelay<TContext, TMessage> : IOutboxRelay
    where TContext : DbContext
    where TMessage : class, IOutboxMessage
{
    private const int MaxErrorLength = 1000;

    // A long backlog is delivered over several calls, so it never holds up a request for long.
    private const int MaxPassesPerCall = 10;

    private readonly IServiceScopeFactory _scopes;
    private readonly IEventBus _bus;
    private readonly TimeProvider _time;
    private readonly ILogger<OutboxRelay<TContext, TMessage>> _logger;
    private readonly int _batchSize;
    private readonly int _maxRetries;
    private readonly int _pollSeconds;
    private readonly int _maxRetryDelaySeconds;
    private readonly string _claimSql;

    // One pass at a time, so two passes never deliver events with one key out of order.
    private readonly SemaphoreSlim _gate = new(1, 1);

    // Keys whose oldest pending event failed, and when it may be tried again. Read and written only
    // inside the gate.
    private readonly Dictionary<string, DateTimeOffset> _retryAt = new(StringComparer.Ordinal);

    public OutboxRelay(
        string module,
        string schema,
        IServiceScopeFactory scopes,
        IEventBus bus,
        IOptions<OutboxRelayOptions> options,
        TimeProvider time,
        ILogger<OutboxRelay<TContext, TMessage>> logger)
    {
        if (schema.Length == 0 || !schema.All(c => c is >= 'a' and <= 'z' or '_'))
        {
            throw new ArgumentException($"'{schema}' is not a schema name.", nameof(schema));
        }

        Module = module;
        _scopes = scopes;
        _bus = bus;
        _time = time;
        _logger = logger;
        _batchSize = Math.Max(1, options.Value.BatchSize);
        _maxRetries = Math.Max(1, options.Value.MaxRetries);
        _pollSeconds = Math.Max(1, options.Value.PollSeconds);
        _maxRetryDelaySeconds = Math.Max(_pollSeconds, options.Value.MaxRetryDelaySeconds);

        // The schema is the module's own constant, checked above; the values are parameters.
        _claimSql = $$"""
            SELECT * FROM {{schema}}.outbox_messages
            WHERE "Status" = {0} AND NOT ("Key" = ANY({1}))
            ORDER BY "CreatedAtUtc"
            LIMIT {2}
            FOR UPDATE SKIP LOCKED
            """;
    }

    public string Module { get; }

    public async Task<int> DeliverPendingAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var delivered = 0;
            for (var pass = 0; pass < MaxPassesPerCall; pass++)
            {
                await using var scope = _scopes.CreateAsyncScope();
                var (claimed, sent) = await RunPassAsync(scope.ServiceProvider.GetRequiredService<TContext>(), cancellationToken);
                delivered += sent;

                // A short batch means nothing else is pending; one that delivered nothing would only repeat itself.
                if (claimed < _batchSize || sent == 0)
                {
                    break;
                }
            }

            return delivered;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<(int Claimed, int Delivered)> RunPassAsync(TContext db, CancellationToken cancellationToken)
    {
        // The EF in-memory provider, in some module tests, has no transactions to claim rows with.
        if (!db.Database.IsRelational())
        {
            return (0, 0);
        }

        var now = _time.GetUtcNow();
        foreach (var due in _retryAt.Where(entry => entry.Value <= now).Select(entry => entry.Key).ToList())
        {
            _retryAt.Remove(due);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        var rows = await ClaimAsync(db, [.. _retryAt.Keys], cancellationToken);
        if (rows.Count == 0)
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return (0, 0);
        }

        var failedKeys = new HashSet<string>(StringComparer.Ordinal);
        var delivered = 0;

        foreach (var row in rows)
        {
            // An earlier event with this key failed in this pass, so this one waits for it.
            if (failedKeys.Contains(row.Key))
            {
                continue;
            }

            var result = await _bus.PublishAsync(ToMessage(row), cancellationToken);
            if (result.Delivered)
            {
                row.Status = OutboxMessageStatus.Processed;
                row.ProcessedAtUtc = now.UtcDateTime;
                row.LastError = null;
                delivered++;
                continue;
            }

            failedKeys.Add(row.Key);
            row.RetryCount++;
            row.LastError = Truncate(result.Error ?? "Delivery failed.");

            if (result.Rejected || row.RetryCount >= _maxRetries)
            {
                row.Status = OutboxMessageStatus.Poisoned;
                row.ProcessedAtUtc = now.UtcDateTime;
                _logger.LogError(
                    "{Module} event {Id} ({EventType}, key {Key}) is Poisoned after {Attempts} attempt(s) and needs review: {Error}",
                    Module, row.Id, row.EventType, row.Key, row.RetryCount, row.LastError);
            }
            else
            {
                var delay = RetryDelay(row.RetryCount);
                _retryAt[row.Key] = now + delay;
                _logger.LogWarning(
                    "{Module} event {Id} ({EventType}, key {Key}) failed, attempt {Attempt} of {MaxRetries}; next try in {DelaySeconds} s: {Error}",
                    Module, row.Id, row.EventType, row.Key, row.RetryCount, _maxRetries, delay.TotalSeconds, row.LastError);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        if (delivered > 0)
        {
            _logger.LogInformation("{Module}: delivered {Count} event(s)", Module, delivered);
        }

        return (rows.Count, delivered);
    }

    private Task<List<TMessage>> ClaimAsync(TContext db, List<string> waiting, CancellationToken cancellationToken)
    {
        var outbox = db.Set<TMessage>();

        if (db.Database.IsNpgsql())
        {
            return outbox.FromSqlRaw(_claimSql, OutboxMessageStatus.Pending, waiting.ToArray(), _batchSize)
                .ToListAsync(cancellationToken);
        }

        // SQLite in the module tests: one connection, so there is nothing to lock against.
        return outbox
            .Where(row => row.Status == OutboxMessageStatus.Pending && !waiting.Contains(row.Key))
            .OrderBy(row => row.CreatedAtUtc)
            .Take(_batchSize)
            .ToListAsync(cancellationToken);
    }

    private TimeSpan RetryDelay(int failures) =>
        TimeSpan.FromSeconds(Math.Min(_pollSeconds * Math.Pow(2, Math.Min(failures - 1, 16)), _maxRetryDelaySeconds));

    private static EventMessage ToMessage(TMessage row) =>
        new(row.Topic, row.Key, row.EventType, row.Payload, ReadHeaders(row.HeadersJson), row.CorrelationId);

    private static IReadOnlyDictionary<string, string> ReadHeaders(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new Dictionary<string, string>();
        }
        catch (JsonException)
        {
            // The subscribers fall back to the payload for the event ID and type.
            return new Dictionary<string, string>();
        }
    }

    private static string Truncate(string error) => error.Length <= MaxErrorLength ? error : error[..MaxErrorLength];
}
