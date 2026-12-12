using System.Diagnostics.Metrics;

namespace TraceabilityService.Observability;

/// <summary>
/// Business metrics for Traceability (SCRUM-127): upstream snapshot lookups.
/// Recorded on a .NET meter. Nothing exports them since /metrics and Prometheus were removed; a meter
/// costs nothing until a listener such as dotnet-counters or an OpenTelemetry exporter subscribes.
/// </summary>
public static class TraceabilityMetrics
{
    public const string MeterName = "Wonrich.Traceability";

    private static readonly Meter Meter = new(MeterName);

    /// <summary>Upstream snapshot lookups, by the status they left the snapshot in.</summary>
    private static readonly Counter<long> UpstreamResolutions = Meter.CreateCounter<long>(
        "traceability_upstream_resolutions_total",
        "lookups",
        "Upstream snapshot lookup attempts, by resulting status (Resolved, PendingRetry, Unavailable).");

    public static void RecordUpstreamResolution(Domain.Entities.ResolutionStatus status) =>
        UpstreamResolutions.Add(1, new KeyValuePair<string, object?>("status", status.ToString()));
}
