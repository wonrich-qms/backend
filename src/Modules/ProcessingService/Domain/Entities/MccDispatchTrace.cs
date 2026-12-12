using System.ComponentModel.DataAnnotations;

namespace ProcessingService.Domain.Entities;

/// <summary>
/// Processing's record of an MCC dispatch note it has unloaded from: created at the first unload,
/// with the note's details as MCC and Intake gave them and how much has been unloaded since.
/// Supports partial unload: one dispatch can be split across multiple tanks via ProcessingRunStoringAllocation.
/// Dispatch Reference remains UNIQUE in this table and in ProcessingRuns.
/// </summary>
public class MccDispatchTrace
{
    public Guid Id { get; set; }

    [MaxLength(50)]
    public string Reference { get; set; } = string.Empty; // DN-20260915-01 UNIQUE

    [MaxLength(50)]
    public string BowserRegistration { get; set; } = string.Empty;

    public DateTime? DispatchDate { get; set; }

    public decimal TotalQuantityLitres { get; set; }

    [MaxLength(100)]
    public string DispatchedBy { get; set; } = string.Empty;

    public DateTime RecordedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime LastSyncedAtUtc { get; set; }

    public decimal TotalUnloadedKg { get; set; }

    public decimal RemainingKg => TotalQuantityLitres - TotalUnloadedKg;
}
