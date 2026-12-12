using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ProcessingService.Infrastructure.Persistence;
using Wonrich.MccIntake.Contracts.Queries;

namespace ProcessingService.Application.MccDispatch;

/// <summary>
/// MCC dispatch notes for Processing. The notes come from the MCC and Intake module in the same process
/// (<see cref="IDispatchNoteQueries"/>); how much of each has been unloaded is Processing's own data.
/// Supports PARTIAL UNLOAD: one dispatch split across several tanks while DispatchNumber stays unique.
/// A failure to read either is not hidden: the caller's request fails rather than going ahead on a guess.
/// </summary>
public sealed class RealMccDispatchClient(ProcessingDbContext db, IDispatchNoteQueries dispatchNotes) : IMccDispatchClient
{
    // How far past the requested number the list looks, since fully unloaded dispatches are left out.
    private const int ListLookAhead = 3;

    public async Task<bool> ExistsAsync(string dispatchNumber, CancellationToken cancellationToken) =>
        Normalize(dispatchNumber) is { } normalized
        && await dispatchNotes.FindAsync(normalized, cancellationToken) is not null;

    public async Task<MccDispatchDto?> GetAsync(string dispatchNumber, CancellationToken cancellationToken) =>
        Normalize(dispatchNumber) is { } normalized
        && await dispatchNotes.FindAsync(normalized, cancellationToken) is { } note
            ? ToDto(note)
            : null;

    public async Task<IReadOnlyList<MccDispatchDto>> ListRecentAsync(int take, CancellationToken cancellationToken)
    {
        var notes = await dispatchNotes.ListRecentAsync(take * ListLookAhead, cancellationToken);
        if (notes.Count == 0)
        {
            return [];
        }

        var unloaded = await UnloadedAsync([.. notes.Select(note => note.Reference)], cancellationToken);

        return
        [
            .. notes
                .Where(note => note.TotalQuantityLitres - unloaded.GetValueOrDefault(note.Reference) > 0.01m)
                .Take(take)
                .Select(ToDto),
        ];
    }

    // Already unloaded per dispatch: the largest of the runs' quantities, their storing-tank
    // allocations and the trace's running total, as ProcessingRunService and the validate endpoint count it.
    private async Task<Dictionary<string, decimal>> UnloadedAsync(List<string> references, CancellationToken cancellationToken)
    {
        var fromRuns = await db.ProcessingRuns.AsNoTracking()
            .Where(run => references.Contains(run.DispatchNumber))
            .GroupBy(run => run.DispatchNumber)
            .Select(group => new { Reference = group.Key, Kg = group.Sum(run => run.QuantityKg) })
            .ToListAsync(cancellationToken);

        var fromAllocations = await db.ProcessingRunStoringAllocations.AsNoTracking()
            .Where(allocation => references.Contains(allocation.ProcessingRun.DispatchNumber))
            .GroupBy(allocation => allocation.ProcessingRun.DispatchNumber)
            .Select(group => new { Reference = group.Key, Kg = group.Sum(allocation => allocation.QuantityKg) })
            .ToListAsync(cancellationToken);

        var fromTraces = await db.MccDispatchTraces.AsNoTracking()
            .Where(trace => references.Contains(trace.Reference))
            .Select(trace => new { trace.Reference, Kg = trace.TotalUnloadedKg })
            .ToListAsync(cancellationToken);

        var unloaded = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
        foreach (var (reference, kg) in fromRuns.Select(x => (x.Reference, x.Kg))
                     .Concat(fromAllocations.Select(x => (x.Reference, x.Kg)))
                     .Concat(fromTraces.Select(x => (x.Reference, x.Kg))))
        {
            unloaded[reference] = Math.Max(unloaded.GetValueOrDefault(reference), kg);
        }

        return unloaded;
    }

    // DN-YYYYMMDD-NN, upper case; null when it cannot be a dispatch number.
    private static string? Normalize(string dispatchNumber)
    {
        if (string.IsNullOrWhiteSpace(dispatchNumber))
        {
            return null;
        }

        var normalized = dispatchNumber.Trim().ToUpperInvariant();
        return normalized.StartsWith("DN-", StringComparison.Ordinal) ? normalized : null;
    }

    private static MccDispatchDto ToDto(DispatchNoteSummary note) => new()
    {
        Reference = note.Reference,
        BowserRegistration = note.BowserRegistration,
        DispatchDate = note.DispatchDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        TotalQuantityLitres = note.TotalQuantityLitres,
        DispatchedBy = note.DispatchedBy ?? string.Empty,
        RecordedAtUtc = note.RecordedAtUtc,
    };
}
