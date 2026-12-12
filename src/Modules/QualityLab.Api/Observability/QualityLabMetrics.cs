using System.Diagnostics.Metrics;

namespace QualityLab.Api.Observability;

/// <summary>
/// Business metrics for Quality Lab (SCRUM-111): determinations, the outbox backlog and stage events.
/// Recorded on a .NET meter. Nothing exports them since /metrics and Prometheus were removed; a meter
/// costs nothing until a listener such as dotnet-counters or an OpenTelemetry exporter subscribes.
/// </summary>
public static class QualityLabMetrics
{
    public const string MeterName = "Wonrich.QualityLab";

    private static readonly Meter Meter = new(MeterName);

    private static long _outboxBacklog;

    /// <summary>Final lab determinations: result = "pass" (batch cleared) or "fail" (batch failed).</summary>
    private static readonly Counter<long> Determinations = Meter.CreateCounter<long>(
        "quality_lab_determinations_total",
        "determinations",
        "Final lab determinations, by result (pass = batch cleared, fail = batch failed).");

    private static readonly Counter<long> StageEventsReceived = Meter.CreateCounter<long>(
        "quality_lab_stage_events_received_total",
        "events",
        "Processing stage events received from Kafka, by event type.");

    /// <summary>Outbox rows not yet published (Pending) or failed for good (Poisoned). Sustained growth = broker outage.</summary>
    private static readonly ObservableGauge<long> OutboxBacklog = Meter.CreateObservableGauge(
        "quality_lab_outbox_backlog",
        () => Interlocked.Read(ref _outboxBacklog),
        "messages",
        "Outbox messages Pending or Poisoned (SCRUM-24).");

    /// <summary>Call from the determination code (SCRUM-23) when a batch is cleared or failed.</summary>
    public static void RecordDetermination(bool passed) =>
        Determinations.Add(1, new KeyValuePair<string, object?>("result", passed ? "pass" : "fail"));

    /// <summary>Call after the outbox relay counts the rows still Pending or Poisoned.</summary>
    public static void SetOutboxBacklog(long count) => Interlocked.Exchange(ref _outboxBacklog, count);

    /// <summary>Call for each stage event received, with a bounded event type label.</summary>
    public static void RecordStageEvent(string eventType) =>
        StageEventsReceived.Add(1, new KeyValuePair<string, object?>("event_type", eventType));
}
