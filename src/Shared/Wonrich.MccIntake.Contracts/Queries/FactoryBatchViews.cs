namespace Wonrich.MccIntake.Contracts.Queries;

/// <summary>A production batch created at factory intake (SCRUM-9), as read back.</summary>
public sealed record BatchView(
    string Reference,
    string DispatchNoteReference,
    DateOnly BatchDate,
    DateTime ArrivedAtLocal,
    decimal ArrivalTemperatureCelsius,
    string? ScreenedBy,
    DateTime CreatedAtUtc);

/// <summary>A batch resolved back to everything that went into it (SCRUM-12).</summary>
public sealed record BatchTraceView(
    string BatchReference,
    DateOnly BatchDate,
    DateTime CreatedAtUtc,
    DateTime ArrivedAtLocal,
    string? ScreenedBy,
    DateTime ScreenedAtUtc,
    string DispatchNoteReference,
    string BowserRegistration,
    string DriverName,
    DateTime DispatchedAtLocal,
    string? DispatchedBy,
    DateTime DispatchRecordedAtUtc,
    decimal TotalDispatchedLitres,
    IReadOnlyList<TracedTankView> Tanks,
    IReadOnlyList<SocietyRiskView> SocietiesByMargin,
    IReadOnlyList<string> Missing);

/// <summary>One tank the batch drew from.</summary>
public sealed record TracedTankView(
    string TankCode,
    string TankName,
    decimal QuantityDrawnLitres,
    IReadOnlyList<TracedConsignmentView> Consignments,
    IReadOnlyList<string> Missing);

/// <summary>
/// One consignment that contributed to the batch. Missing says what could not be resolved for it,
/// and is empty when everything upstream was present. TightestMargin is
/// <see cref="MeasureMargin.Unknown"/> when it has no gate results.
/// </summary>
public sealed record TracedConsignmentView(
    string Reference,
    string SocietyCode,
    string SocietyName,
    IReadOnlyList<string> CanLabels,
    decimal QuantityLitres,
    decimal QuantityKg,
    DateTime ArrivalAtLocal,
    string? RegisteredBy,
    DateTime RegisteredAtUtc,
    DateTime PouredAtUtc,
    string? PouredBy,
    TracedQualityTestView? QualityTest,
    decimal TightestMargin,
    IReadOnlyList<string> Missing);

/// <summary>The gate results recorded for a consignment.</summary>
public sealed record TracedQualityTestView(
    decimal FatPercent,
    decimal RawLactometerReading,
    decimal TemperatureCelsius,
    decimal WaterPercent,
    string KqColour,
    decimal CorrectedClr,
    decimal Snf,
    decimal TotalSolids,
    string StabilityGrade,
    string PassedAlcoholAt,
    string Verdict,
    string? TestedBy,
    DateTime TestedAtUtc,
    IReadOnlyList<MeasureMargin> Margins);

/// <summary>A society's standing across everything it contributed to this batch.</summary>
public sealed record SocietyRiskView(
    string SocietyCode,
    string SocietyName,
    int ConsignmentCount,
    decimal TightestMargin,
    string? TightestMeasure);

/// <summary>How close one measure sat to the limit that would have rejected it.</summary>
/// <param name="Measure">What was measured.</param>
/// <param name="Value">The recorded value.</param>
/// <param name="Threshold">The limit it was judged against.</param>
/// <param name="Margin">
/// How much room it had, as a fraction of the scale. Zero means it sat exactly on the limit;
/// negative means it was past it.
/// </param>
public sealed record MeasureMargin(string Measure, string Value, string Threshold, decimal Margin)
{
    /// <summary>The margin given when there are no gate results to judge.</summary>
    public const decimal Unknown = -1m;
}
