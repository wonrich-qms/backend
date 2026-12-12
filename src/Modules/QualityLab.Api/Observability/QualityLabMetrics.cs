using System.Diagnostics.Metrics;

namespace QualityLab.Api.Observability;

/// <summary>
/// Business metrics for Quality Lab (SCRUM-111): determinations.
/// Recorded on a .NET meter. Nothing exports them since /metrics and Prometheus were removed; a meter
/// costs nothing until a listener such as dotnet-counters or an OpenTelemetry exporter subscribes.
/// </summary>
public static class QualityLabMetrics
{
    public const string MeterName = "Wonrich.QualityLab";

    private static readonly Meter Meter = new(MeterName);

    /// <summary>Final lab determinations: result = "pass" (batch cleared) or "fail" (batch failed).</summary>
    private static readonly Counter<long> Determinations = Meter.CreateCounter<long>(
        "quality_lab_determinations_total",
        "determinations",
        "Final lab determinations, by result (pass = batch cleared, fail = batch failed).");

    /// <summary>Call from the determination code (SCRUM-23) when a batch is cleared or failed.</summary>
    public static void RecordDetermination(bool passed) =>
        Determinations.Add(1, new KeyValuePair<string, object?>("result", passed ? "pass" : "fail"));
}
