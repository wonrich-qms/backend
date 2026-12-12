using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProcessingService.Infrastructure.Persistence;
using QualityLab.Api.Infrastructure.Persistence;
using TraceabilityService.Api.Infrastructure.Persistence;
using Wonrich.Events;
using Wonrich.Processing.Contracts.Events;
using Wonrich.QualityLab.Contracts.Events;
using LabOutboxWriter = QualityLab.Api.Application.Outbox.IOutboxWriter;
using LabWorkItem = QualityLab.Api.Domain.Entities.BatchWorkItem;
using ProcessingOutboxMessage = ProcessingService.Domain.Entities.OutboxMessage;
using ProcessingOutboxWriter = ProcessingService.Application.Outbox.IOutboxWriter;
using TraceBatch = TraceabilityService.Domain.Entities.BatchRecord;

namespace Wonrich.Api.Tests;

/// <summary>
/// One batch's events through the modules, written the way the modules write them: into the
/// publisher's outbox, in a transaction of its own. What reaches the other modules is then up to
/// the relays.
/// </summary>
public sealed class EventFlow(int dayOfYear)
{
    public const string StageTopic = "wonrich.processing.stage-events.v1";
    public const string DeterminationTopic = "wonrich.quality-lab.batch-determinations.v1";
    public const string MixingTank = "MT-01";
    public const string StoringTank = "ST-01";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(20);

    private readonly string _suffix = Guid.NewGuid().ToString("N")[..8];

    // [day]-[product]-[letter], as Processing names batches; the suffix keeps each test's batch its own.
    public string BatchCode => $"{dayOfYear}-FM-{_suffix}";

    private string Dispatch => $"DN-EVENTS-{_suffix}";

    private DateTime At(int minutes) =>
        new DateTime(2026, 1, 1, 3, 0, 0, DateTimeKind.Utc).AddDays(dayOfYear - 1).AddMinutes(minutes);

    /// <summary>
    /// Processing allocates the batch to a mixing tank and completes its run. With
    /// <paramref name="poisoned"/>, both events are saved as given up on, as if every retry had failed.
    /// </summary>
    public async Task CompleteProcessingRunAsync(IServiceProvider services, bool poisoned = false)
    {
        await using var scope = services.CreateAsyncScope();
        var outbox = scope.ServiceProvider.GetRequiredService<ProcessingOutboxWriter>();
        var db = scope.ServiceProvider.GetRequiredService<ProcessingDbContext>();

        await outbox.WriteAsync(StageTopic, BatchCode, new MilkAllocatedToMixingTankEvent
        {
            BatchId = BatchCode, BatchCode = BatchCode, DispatchNumber = Dispatch, SourceStoringTankCode = StoringTank,
            DestinationMixingTankCode = MixingTank,
            ProductType = "FM", AllocatedAtUtc = At(0), AllocatedBy = "tech-1", TimestampUtc = At(0),
        }, "events-test", CancellationToken.None);
        await outbox.WriteAsync(StageTopic, BatchCode, new ProcessingCompletedEvent
        {
            BatchId = BatchCode, DispatchNumber = Dispatch, MixingTankCode = MixingTank, SourceStoringTankCode = StoringTank,
            CompletedAtUtc = At(90), CompletedBy = "tech-3", TimestampUtc = At(90),
        }, "events-test", CancellationToken.None);

        if (poisoned)
        {
            foreach (var row in db.ChangeTracker.Entries<ProcessingOutboxMessage>().Select(entry => entry.Entity))
            {
                row.Status = OutboxMessageStatus.Poisoned;
                row.RetryCount = 20;
                row.LastError = SimulatedFailure;
                row.ProcessedAtUtc = DateTime.UtcNow;
            }
        }

        await db.SaveChangesAsync();
    }

    public const string SimulatedFailure = "Simulated: the lab's database was down.";

    /// <summary>Quality Lab clears the batch.</summary>
    public async Task ClearAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        var outbox = scope.ServiceProvider.GetRequiredService<LabOutboxWriter>();
        var db = scope.ServiceProvider.GetRequiredService<QualityLabDbContext>();

        outbox.Write(DeterminationTopic, BatchCode, new BatchClearedEvent
        {
            BatchId = BatchCode, DispatchNumber = Dispatch, ProductLine = "FM", TimestampUtc = At(300),
            DeterminationId = Guid.NewGuid(), DeterminedBy = "analyst-1", DeterminedAtUtc = At(300),
        });

        await db.SaveChangesAsync();
    }

    /// <summary>What the after-write delivery does: every module's outbox, now.</summary>
    public static async Task DeliverAllAsync(IServiceProvider services)
    {
        foreach (var relay in services.GetServices<IOutboxRelay>())
        {
            await relay.DeliverPendingAsync(CancellationToken.None);
        }
    }

    /// <summary>The status of each of the batch's rows in Processing's outbox, oldest first.</summary>
    public async Task<List<string>> ProcessingOutboxAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ProcessingDbContext>().OutboxMessages.AsNoTracking()
            .Where(row => row.Key == BatchCode).OrderBy(row => row.CreatedAtUtc).Select(row => row.Status).ToListAsync();
    }

    public async Task<List<string>> LabOutboxAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<QualityLabDbContext>().OutboxMessages.AsNoTracking()
            .Where(row => row.Key == BatchCode).Select(row => row.Status).ToListAsync();
    }

    /// <summary>The batch in Quality Lab's work queue, if it is there.</summary>
    public async Task<LabWorkItem?> WorkItemAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<QualityLabDbContext>().BatchWorkItems.AsNoTracking()
            .SingleOrDefaultAsync(item => item.BatchCode == BatchCode);
    }

    /// <summary>The batch's record in Traceability's read model, if it is there.</summary>
    public async Task<TraceBatch?> TraceAsync(IServiceProvider services)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<TraceabilityDbContext>().BatchRecords.AsNoTracking()
            .SingleOrDefaultAsync(batch => batch.BatchId == BatchCode);
    }

    /// <summary>Waits for <paramref name="done"/>, checking every quarter of a second, for up to 20 seconds.</summary>
    public static async Task EventuallyAsync(Func<Task<bool>> done, string what)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!await done())
        {
            if (DateTime.UtcNow > deadline)
            {
                throw new TimeoutException($"Not within {Timeout.TotalSeconds} s: {what}");
            }

            await Task.Delay(250);
        }
    }
}
