namespace Wonrich.MccIntake.Contracts.Queries;

/// <summary>
/// MCC and Intake's bowser dispatch notes (SCRUM-8), for the other modules in the same process:
/// Processing checks the note before unloading a bowser. The MCC and Intake module implements it.
/// </summary>
public interface IDispatchNoteQueries
{
    /// <summary>The dispatch note with this reference, e.g. DN-20260910-01, or null when there is none.</summary>
    Task<DispatchNoteSummary?> FindAsync(string reference, CancellationToken cancellationToken);

    /// <summary>The most recently recorded dispatch notes, newest first.</summary>
    Task<IReadOnlyList<DispatchNoteSummary>> ListRecentAsync(int take, CancellationToken cancellationToken);
}

/// <summary>A dispatch note as the other modules see it.</summary>
/// <param name="Reference">DN-YYYYMMDD-NN.</param>
/// <param name="BowserRegistration">The bowser that carried the milk.</param>
/// <param name="DispatchDate">The local date the bowser left the centre.</param>
/// <param name="TotalQuantityLitres">Everything the bowser drew, summed over its tanks.</param>
/// <param name="DispatchedBy">Who recorded the note, if known.</param>
/// <param name="RecordedAtUtc">When the note was recorded.</param>
public sealed record DispatchNoteSummary(
    string Reference,
    string BowserRegistration,
    DateOnly DispatchDate,
    decimal TotalQuantityLitres,
    string? DispatchedBy,
    DateTime RecordedAtUtc);
