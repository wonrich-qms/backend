using QualityLab.Api.Domain.Entities;
using QualityLab.Api.Application.WorkQueue;

namespace QualityLab.Tests;

/// <summary>
/// Contract test for ProcessingCompletedSubscriber.
/// Verifies the subscriber correctly parses REAL Processing Service event payloads
/// and derives product line from batch codes.
/// </summary>
public class ProcessingCompletedContractTests
{
    /// <summary>
    /// Real-world JSON payload captured from the Processing Service (SCRUM-68).
    /// The eventType is in the event's headers, not in the body.
    /// Body is camelCase: { eventId, batchId, dispatchNumber, completedAtUtc, mixingTankCode }
    /// </summary>
    private const string RealProcessingCompletedPayload = """
        {
            "eventId": "f47ac10b-58cc-4372-a567-0e02b2c3d479",
            "batchId": "265-FM-A",
            "dispatchNumber": "DSP-2026-0915-001",
            "completedAtUtc": "2026-09-15T14:30:00Z",
            "mixingTankCode": "MT-03",
            "sourceStoringTankCode": "ST-02"
        }
        """;

    [Fact]
    public void DeriveProductLine_FromFmBatchCode()
    {
        var result = ProcessingCompletedSubscriber.DeriveProductLine("265-FM-A");
        Assert.Equal(ProductLine.FM, result);
    }

    [Fact]
    public void DeriveProductLine_FromSyBatchCode()
    {
        var result = ProcessingCompletedSubscriber.DeriveProductLine("1-SY-A");
        Assert.Equal(ProductLine.SY, result);
    }

    [Fact]
    public void DeriveProductLine_FromFlmBatchCode()
    {
        var result = ProcessingCompletedSubscriber.DeriveProductLine("42-FLM-B");
        Assert.Equal(ProductLine.FLM, result);
    }

    [Fact]
    public void DeriveProductLine_FromDyBatchCode()
    {
        var result = ProcessingCompletedSubscriber.DeriveProductLine("100-DY-C");
        Assert.Equal(ProductLine.DY, result);
    }

    [Fact]
    public void DeriveProductLine_FromCdBatchCode()
    {
        var result = ProcessingCompletedSubscriber.DeriveProductLine("7-CD-A");
        Assert.Equal(ProductLine.CD, result);
    }

    [Fact]
    public void DeriveProductLine_FromSkBatchCode()
    {
        var result = ProcessingCompletedSubscriber.DeriveProductLine("88-SK-D");
        Assert.Equal(ProductLine.SK, result);
    }

    [Fact]
    public void DeriveProductLine_InvalidCode_ReturnsNull()
    {
        var result = ProcessingCompletedSubscriber.DeriveProductLine("INVALID");
        Assert.Null(result);
    }

    [Fact]
    public void DeriveProductLine_UnknownMiddleSegment_ReturnsNull()
    {
        var result = ProcessingCompletedSubscriber.DeriveProductLine("265-XX-A");
        Assert.Null(result);
    }

    [Fact]
    public void RealPayload_Deserializes_CorrectFields()
    {
        // Deserialize the real Processing payload as the subscriber does
        var evt = System.Text.Json.JsonSerializer.Deserialize<ProcessingCompletedSubscriber.ProcessingCompletedEvent>(
            RealProcessingCompletedPayload,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(evt);
        Assert.Equal(Guid.Parse("f47ac10b-58cc-4372-a567-0e02b2c3d479"), evt.EventId);
        Assert.Equal("265-FM-A", evt.BatchId);  // batch code string, NOT a GUID
        Assert.Equal("DSP-2026-0915-001", evt.DispatchNumber);
        Assert.Equal(new DateTime(2026, 9, 15, 14, 30, 0, DateTimeKind.Utc), evt.CompletedAtUtc);
        Assert.Equal("MT-03", evt.MixingTankCode);
        Assert.Equal("ST-02", evt.SourceStoringTankCode);
    }

    [Fact]
    public void RealPayload_DoesNotContainEventTypeOrStage()
    {
        // The eventType is in the event's headers, NOT in the JSON body.
        // This test verifies our contract doesn't accidentally rely on body-based eventType.
        var raw = System.Text.Json.JsonDocument.Parse(RealProcessingCompletedPayload);
        Assert.False(raw.RootElement.TryGetProperty("eventType", out _),
            "eventType should NOT be in the body — it's a header");
        Assert.False(raw.RootElement.TryGetProperty("stage", out _),
            "stage should NOT be in the body — it's a header");
    }

    [Fact]
    public void MinimalPayload_Deserializes_WithNulls()
    {
        // Even a minimal payload (empty or partial) should deserialize without throwing
        var minimal = """{"dispatchNumber": "DSP-001"}""";
        var evt = System.Text.Json.JsonSerializer.Deserialize<ProcessingCompletedSubscriber.ProcessingCompletedEvent>(
            minimal,
            new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        Assert.NotNull(evt);
        Assert.Equal("DSP-001", evt.DispatchNumber);
        Assert.Null(evt.EventId);
        Assert.Null(evt.CompletedAtUtc);
        Assert.Null(evt.MixingTankCode);
    }

    // ── IsProcessingCompletedEvent predicate tests ─────────────────────────

    [Fact]
    public void IsProcessingCompletedEvent_RealHeaderValue_ReturnsTrue()
    {
        // Processing's OutboxWriter: ["eventType"] = @event.GetType().Name → "ProcessingCompletedEvent"
        Assert.True(ProcessingCompletedSubscriber.IsProcessingCompletedEvent("ProcessingCompletedEvent"));
    }

    [Fact]
    public void IsProcessingCompletedEvent_CaseInsensitive_ReturnsTrue()
    {
        Assert.True(ProcessingCompletedSubscriber.IsProcessingCompletedEvent("processingcompletedevent"));
    }

    [Fact]
    public void IsProcessingCompletedEvent_WrongValue_ReturnsFalse()
    {
        // "ProcessingCompleted" (without "Event" suffix) was the old broken value
        Assert.False(ProcessingCompletedSubscriber.IsProcessingCompletedEvent("ProcessingCompleted"));
    }

    [Fact]
    public void IsProcessingCompletedEvent_OtherStageEvent_ReturnsFalse()
    {
        Assert.False(ProcessingCompletedSubscriber.IsProcessingCompletedEvent("ProcessingStageStartedEvent"));
    }

    [Fact]
    public void IsProcessingCompletedEvent_Null_ReturnsFalse()
    {
        Assert.False(ProcessingCompletedSubscriber.IsProcessingCompletedEvent(null));
    }

    [Fact]
    public void IsProcessingCompletedEvent_Empty_ReturnsFalse()
    {
        Assert.False(ProcessingCompletedSubscriber.IsProcessingCompletedEvent(""));
    }
}
