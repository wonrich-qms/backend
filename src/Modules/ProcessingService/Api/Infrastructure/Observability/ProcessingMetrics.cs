using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace ProcessingService.Api.Infrastructure.Observability;

/// <summary>
/// Business metrics for Processing (SCRUM-90): allocations, stages, holds, unloads and tanks in use.
/// Recorded on a .NET meter. Nothing exports them since /metrics and Prometheus were removed; a meter
/// costs nothing until a listener such as dotnet-counters or an OpenTelemetry exporter subscribes.
/// </summary>
public sealed class ProcessingMetrics
{
    public const string MeterName = "Wonrich.ProcessingService";
    private readonly Meter _meter;

    public readonly Counter<long> AllocationsTotal;
    public readonly Counter<long> StagesTotal;
    public readonly Counter<long> HoldsTotal;
    public readonly Counter<long> UnloadsTotal;
    public readonly UpDownCounter<long> TanksInUse;

    public ProcessingMetrics(IMeterFactory meterFactory)
    {
        _meter = meterFactory.Create(MeterName);

        AllocationsTotal = _meter.CreateCounter<long>("processing_allocations_total", "allocations", "Total milk allocations from storing to mixing");
        StagesTotal = _meter.CreateCounter<long>("processing_stages_total", "stages", "Total processing stages recorded (heating, homogeniser, pasteuriser, cooling)");
        HoldsTotal = _meter.CreateCounter<long>("processing_holds_total", "holds", "Total held consignments");
        UnloadsTotal = _meter.CreateCounter<long>("processing_unloads_total", "unloads", "Total milk unloads into storing tanks");
        TanksInUse = _meter.CreateUpDownCounter<long>("processing_tanks_in_use", "tanks", "Current tanks in use");
    }

    public void RecordAllocation(string productCode, string facility)
    {
        var tags = new TagList { { "product", productCode }, { "facility", facility } };
        AllocationsTotal.Add(1, tags);
    }

    public void RecordStage(string stageName)
    {
        var tags = new TagList { { "stage", stageName } };
        StagesTotal.Add(1, tags);
    }

    public void RecordHold() => HoldsTotal.Add(1);
    public void RecordUnload() => UnloadsTotal.Add(1);
}
