using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using QualityLab.Api.Domain.Entities;
using QualityLab.Api.Infrastructure.Persistence;
using Wonrich.Events;

namespace QualityLab.Api.Application.WorkQueue;

/// <summary>
/// Adds a batch to the lab's work queue when Processing completes its run (SCRUM-20 DoD 4),
/// delivered in the same process from Processing's outbox.
///
/// Processing's event contract (SCRUM-68):
///   Topic = <c>wonrich.processing.stage-events.v1</c>
///   Key   = batch code (e.g. "265-FM-A")
///   Header "eventType" = "ProcessingCompletedEvent"
///   Payload (camelCase JSON): { "eventId", "batchId", "dispatchNumber", "completedAtUtc", "sourceStoringTankCode", ... }
/// The product line is taken from the batch code's middle segment (265-FM-A → FM), and the storing
/// tank is the one the batch was drawn from. An event without it leaves the work item's storing tank empty.
///
/// Idempotent: a batch already in the queue is left as it is, so a redelivered event changes nothing.
/// </summary>
public sealed class ProcessingCompletedSubscriber(
    IServiceScopeFactory scopes,
    TimeProvider time,
    ILogger<ProcessingCompletedSubscriber> logger) : IEventSubscriber
{
    internal const string Topic = "wonrich.processing.stage-events.v1";

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public string Name => "quality-lab:work-queue";

    public bool Handles(EventMessage message) =>
        string.Equals(message.Topic, Topic, StringComparison.Ordinal)
        && IsProcessingCompletedEvent(message.Header("eventType") ?? message.EventType);

    public async Task HandleAsync(EventMessage message, CancellationToken cancellationToken)
    {
        // Processing keys its stage events by batch code.
        var batchCode = message.Key;
        if (string.IsNullOrWhiteSpace(batchCode))
        {
            throw new EventRejectedException("The ProcessingCompleted event has no key, so no batch code.");
        }

        ProcessingCompletedEvent? completed;
        try
        {
            completed = JsonSerializer.Deserialize<ProcessingCompletedEvent>(message.Payload, Json);
        }
        catch (JsonException ex)
        {
            throw new EventRejectedException($"The ProcessingCompleted payload is not the contract's JSON: {ex.Message}", ex);
        }

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<QualityLabDbContext>();

        if (await db.BatchWorkItems.AnyAsync(b => b.BatchCode == batchCode, cancellationToken))
        {
            logger.LogDebug("Batch {BatchCode} is already in the work queue", batchCode);
            return;
        }

        var productLine = DeriveProductLine(batchCode);
        if (productLine is null)
        {
            logger.LogWarning("No product line in batch code '{BatchCode}'; queued as FM", batchCode);
            productLine = ProductLine.FM;
        }

        var now = time.GetUtcNow().UtcDateTime;
        db.BatchWorkItems.Add(new BatchWorkItem
        {
            Id = Guid.NewGuid(),
            BatchCode = batchCode,
            DispatchNumber = string.IsNullOrWhiteSpace(completed?.DispatchNumber) ? $"DSP-{batchCode}" : completed.DispatchNumber,
            ProductLine = productLine.Value,
            StoringTankCode = string.IsNullOrWhiteSpace(completed?.SourceStoringTankCode) ? null : completed.SourceStoringTankCode,
            CompletionTimeUtc = completed?.CompletedAtUtc ?? now,
            Status = BatchStatus.AwaitingPanel,
            CreatedAtUtc = now,
            UpdatedAtUtc = now,
        });

        // A failure here, the batch being queued at the same moment by another delivery included,
        // fails the delivery; the retry finds the batch already queued.
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Batch {BatchCode} ({ProductLine}) added to the work queue", batchCode, productLine);
    }

    /// <summary>
    /// Whether an eventType is Processing's completion event. Processing's OutboxWriter sets it to
    /// <c>@event.GetType().Name</c>, which is <c>"ProcessingCompletedEvent"</c>.
    /// </summary>
    internal static bool IsProcessingCompletedEvent(string? eventType) =>
        string.Equals(eventType, "ProcessingCompletedEvent", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// The <see cref="ProductLine"/> in a batch code "[day]-[ProductLine]-[letter]", e.g. "265-FM-A" → FM.
    /// </summary>
    internal static ProductLine? DeriveProductLine(string batchCode)
    {
        var parts = batchCode.Split('-');
        if (parts.Length < 2)
        {
            return null;
        }

        return Enum.TryParse<ProductLine>(parts[1], true, out var productLine) ? productLine : null;
    }

    /// <summary>
    /// The fields of Processing's ProcessingCompletedEvent the queue needs (SCRUM-68 contract),
    /// from camelCase JSON: { eventId, batchId, dispatchNumber, completedAtUtc, mixingTankCode, sourceStoringTankCode, ... }.
    /// </summary>
    internal sealed class ProcessingCompletedEvent
    {
        public Guid? EventId { get; set; }

        // Processing puts the batch code here ("265-FM-A"), not a GUID.
        public string? BatchId { get; set; }

        public string? DispatchNumber { get; set; }

        public DateTime? CompletedAtUtc { get; set; }

        public string? MixingTankCode { get; set; }

        public string? SourceStoringTankCode { get; set; }
    }
}
