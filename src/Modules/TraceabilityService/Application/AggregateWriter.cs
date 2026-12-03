using Microsoft.EntityFrameworkCore;
using TraceabilityService.Api.Infrastructure.Persistence;
using TraceabilityService.Domain.Entities;

namespace TraceabilityService.Application;

/// <summary>
/// How one event moves a batch's row in each aggregate table. DeviationCount on
/// daily_quality_aggregates moves by the sum of the checkpoint counts.
/// </summary>
public sealed record AggregateDelta
{
    public int Batches { get; init; }

    public IReadOnlyDictionary<StatusBucket, int> StatusCounts { get; init; } = new Dictionary<StatusBucket, int>();

    public int ProcessingDeviations { get; init; }

    public int LabDeviations { get; init; }

    public IReadOnlyDictionary<string, int> ReasonCodes { get; init; } = new Dictionary<string, int>(StringComparer.Ordinal);

    public int Deviations => ProcessingDeviations + LabDeviations;

    // -1 on the old status's count and +1 on the new one's, or nothing when both are in the
    // same count: Chilling, Processing and AwaitingLab are all Pending.
    public static IReadOnlyDictionary<StatusBucket, int> StatusMove(BatchStatus from, BatchStatus to)
    {
        var (fromBucket, toBucket) = (DeterminationResolver.BucketOf(from), DeterminationResolver.BucketOf(to));
        return fromBucket == toBucket
            ? new Dictionary<StatusBucket, int>()
            : new Dictionary<StatusBucket, int> { [fromBucket] = -1, [toBucket] = 1 };
    }
}

/// <summary>Applies an <see cref="AggregateDelta"/> to both aggregate tables, inside the caller's transaction.</summary>
public interface IAggregateWriter
{
    Task ApplyAsync(BatchRecord batch, DateOnly day, AggregateDelta delta, DateTime now, CancellationToken cancellationToken);
}

/// <summary>
/// <see cref="IAggregateWriter"/> for PostgreSQL. INSERT ... ON CONFLICT DO UPDATE adds to the row atomically, so consumers on
/// other partitions updating the same day cannot lose each other's changes, and a missing row
/// is created. The tables come from the context's model, so a projection rebuild writes its own.
/// </summary>
public sealed class AggregateWriter(TraceabilityDbContext db) : IAggregateWriter
{
#pragma warning disable EF1002 // The table names come from the model; the values are parameters.
    public async Task ApplyAsync(
        BatchRecord batch, DateOnly day, AggregateDelta delta, DateTime now, CancellationToken cancellationToken)
    {
        if (delta.Batches != 0 || delta.StatusCounts.Values.Any(c => c != 0) || delta.Deviations != 0)
        {
            var batches = delta.Batches;
            var pending = delta.StatusCounts.GetValueOrDefault(StatusBucket.Pending);
            var cleared = delta.StatusCounts.GetValueOrDefault(StatusBucket.Cleared);
            var failed = delta.StatusCounts.GetValueOrDefault(StatusBucket.Failed);
            var onHold = delta.StatusCounts.GetValueOrDefault(StatusBucket.OnHold);
            var deviations = delta.Deviations;
            var processing = delta.ProcessingDeviations;
            var lab = delta.LabDeviations;

            // The new row holds the changes; an existing one has them added (EXCLUDED is the new row).
            await db.Database.ExecuteSqlRawAsync($$"""
                INSERT INTO {{db.TableOf<DailyQualityAggregate>()}} AS a
                    ("Date", "ProductLine", "Facility", "BatchCount", "PendingCount", "ClearedCount", "FailedCount", "OnHoldCount",
                     "DeviationCount", "MccDeviationCount", "IntakeDeviationCount", "ProcessingDeviationCount", "LabDeviationCount", "UpdatedAt")
                VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6}, {7},
                        {8}, 0, 0, {9}, {10}, {11})
                ON CONFLICT ("Facility", "Date", "ProductLine") DO UPDATE SET
                    "BatchCount" = a."BatchCount" + EXCLUDED."BatchCount",
                    "PendingCount" = a."PendingCount" + EXCLUDED."PendingCount",
                    "ClearedCount" = a."ClearedCount" + EXCLUDED."ClearedCount",
                    "FailedCount" = a."FailedCount" + EXCLUDED."FailedCount",
                    "OnHoldCount" = a."OnHoldCount" + EXCLUDED."OnHoldCount",
                    "DeviationCount" = a."DeviationCount" + EXCLUDED."DeviationCount",
                    "ProcessingDeviationCount" = a."ProcessingDeviationCount" + EXCLUDED."ProcessingDeviationCount",
                    "LabDeviationCount" = a."LabDeviationCount" + EXCLUDED."LabDeviationCount",
                    "UpdatedAt" = EXCLUDED."UpdatedAt"
                """,
                [day, batch.ProductLine, batch.Facility, batches, pending, cleared, failed, onHold,
                 deviations, processing, lab, now],
                cancellationToken);
        }

        var reasons = db.TableOf<DailyReasonCodeAggregate>();
        foreach (var (code, change) in delta.ReasonCodes.Where(r => r.Value != 0))
        {
            await db.Database.ExecuteSqlRawAsync($$"""
                INSERT INTO {{reasons}} AS a ("Date", "ProductLine", "Facility", "ReasonCode", "DeviationCount", "UpdatedAt")
                VALUES ({0}, {1}, {2}, {3}, {4}, {5})
                ON CONFLICT ("Facility", "Date", "ProductLine", "ReasonCode") DO UPDATE SET
                    "DeviationCount" = a."DeviationCount" + EXCLUDED."DeviationCount",
                    "UpdatedAt" = EXCLUDED."UpdatedAt"
                """,
                [day, batch.ProductLine, batch.Facility, code, change, now],
                cancellationToken);

            // The dashboard lists every row it sums, so a reason that no longer applies is removed.
            await db.Database.ExecuteSqlRawAsync($$"""
                DELETE FROM {{reasons}}
                WHERE "Facility" = {0} AND "Date" = {1} AND "ProductLine" = {2}
                  AND "ReasonCode" = {3} AND "DeviationCount" = 0
                """,
                [batch.Facility, day, batch.ProductLine, code],
                cancellationToken);
        }
    }
#pragma warning restore EF1002
}
