using Microsoft.EntityFrameworkCore;
using TraceabilityService.Api.Infrastructure.Persistence;
using TraceabilityService.Domain.Entities;

namespace TraceabilityService.Application;

/// <summary>
/// Row locks that make events for one batch take turns. The stage, hold and lab consumers run
/// side by side, so two events for a batch can be handled at once; each works out the status
/// from what is stored, and without the lock neither would see the other's event, so one
/// status would overwrite the other and the aggregates would move twice. Taken first in the
/// event's transaction (READ COMMITTED, <c>EfEventUnitOfWork</c>), so everything read after it
/// includes what the other consumer committed. Released when the transaction ends. The table
/// comes from the context's model, so a projection rebuild locks its own rows.
/// </summary>
public static class BatchLocks
{
#pragma warning disable EF1002 // The table name comes from the model; the values are parameters.
    public static Task LockBatchAsync(this TraceabilityDbContext db, string batchId, CancellationToken cancellationToken) =>
        db.Database.IsRelational()
            ? db.Database.ExecuteSqlRawAsync(
                $$"""SELECT 1 FROM {{db.TableOf<BatchRecord>()}} WHERE "BatchId" = {0} FOR UPDATE""", [batchId], cancellationToken)
            : Task.CompletedTask;

    public static Task LockDispatchAsync(this TraceabilityDbContext db, string dispatchNumber, CancellationToken cancellationToken) =>
        db.Database.IsRelational()
            ? db.Database.ExecuteSqlRawAsync(
                $$"""SELECT 1 FROM {{db.TableOf<BatchRecord>()}} WHERE "DispatchRef" = {0} FOR UPDATE""", [dispatchNumber], cancellationToken)
            : Task.CompletedTask;
#pragma warning restore EF1002
}
