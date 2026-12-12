using System.Linq.Expressions;
using MccIntakeService.Domain.Dispatch;
using MccIntakeService.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Wonrich.MccIntake.Contracts.Queries;

namespace MccIntakeService.Application.Dispatch;

/// <summary>The dispatch notes the other modules read in the same process (<see cref="IDispatchNoteQueries"/>).</summary>
public sealed class DispatchNoteQueries(MccIntakeDbContext db) : IDispatchNoteQueries
{
    private static readonly Expression<Func<DispatchNote, DispatchNoteSummary>> Summary = note => new DispatchNoteSummary(
        note.Reference,
        note.BowserRegistration,
        note.DispatchDate,
        note.TotalQuantityLitres,
        note.DispatchedBy,
        note.RecordedAtUtc);

    public async Task<DispatchNoteSummary?> FindAsync(string reference, CancellationToken cancellationToken) =>
        await db.DispatchNotes.AsNoTracking()
            .Where(note => note.Reference == reference)
            .Select(Summary)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<DispatchNoteSummary>> ListRecentAsync(int take, CancellationToken cancellationToken) =>
        await db.DispatchNotes.AsNoTracking()
            .OrderByDescending(note => note.RecordedAtUtc)
            .Take(take)
            .Select(Summary)
            .ToListAsync(cancellationToken);
}
