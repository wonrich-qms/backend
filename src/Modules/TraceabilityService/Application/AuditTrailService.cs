using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TraceabilityService.Api.Contracts;
using TraceabilityService.Api.Infrastructure.Persistence;
using TraceabilityService.Domain.Entities;

namespace TraceabilityService.Application;

/// <summary>
/// The consolidated audit trail (SCRUM-138): one list, across every facility, of who recorded or
/// did what and when, read from three places at query time rather than copied: the consumed
/// events on timeline_events, the records in each resolved upstream snapshot, and Traceability's
/// own audit_entries. Nothing is written here but audit_entries rows, which are never changed.
/// </summary>
public class AuditTrailService(TraceabilityDbContext db, TimeProvider time) : IAuditTrailService
{
    public const int PageSize = 50;
    public const string NoMatchMessage = "No audit entries match these filters. Remove or change a filter and search again.";
    public const string BatchEntityType = "Batch";

    private static readonly JsonSerializerOptions AuditJson = new(JsonSerializerDefaults.Web);

    // Every source as rows of one shape, for the filters, order and paging to be composed over in
    // LINQ (AuditTrailFilter.Apply, which matches text in any case). Snapshot times are JSON
    // strings in UTC with a Z; read as a timestamp and then placed in UTC, each is taken as UTC
    // whatever the server's time zone. EntryId is unique across the sources and breaks ties in
    // the order.
    private const string ConsolidatedSql = $"""
        SELECT 'ConsumedEvent' AS "Source",
               concat('event-', e."Id") AS "EntryId",
               e."OccurredAt" AS "OccurredAt",
               e."RecordedBy" AS "UserId",
               e."EventType" AS "Action",
               e."Checkpoint" AS "Checkpoint",
               e."BatchId" AS "BatchId",
               b."Facility" AS "Facility",
               e."SourceEventId"::text AS "Reference",
               NULL::text AS "Details"
        FROM trace.timeline_events AS e
        JOIN trace.batch_records AS b ON b."BatchId" = e."BatchId"

        UNION ALL
        SELECT 'UpstreamSnapshot', concat('consignment-', s."Id", '-', c.n),
               (c.doc ->> 'registeredAt')::timestamp AT TIME ZONE 'UTC',
               c.doc ->> 'registeredBy', '{AuditActions.ConsignmentRegistered}', 'Mcc',
               s."BatchId", b."Facility", c.doc ->> 'reference', NULL
        FROM trace.upstream_snapshots AS s
        JOIN trace.batch_records AS b ON b."BatchId" = s."BatchId"
        CROSS JOIN LATERAL jsonb_path_query(s."Payload", '$.tanks[*].consignments[*]') WITH ORDINALITY AS c(doc, n)
        WHERE s."ResolutionStatus" = 'Resolved' AND c.doc ->> 'registeredAt' IS NOT NULL

        UNION ALL
        SELECT 'UpstreamSnapshot', concat('dispatch-', s."Id"),
               (s."Payload" -> 'dispatch' ->> 'dispatchedAt')::timestamp AT TIME ZONE 'UTC',
               s."Payload" -> 'dispatch' ->> 'dispatchedBy', '{AuditActions.MilkDispatched}', 'Mcc',
               s."BatchId", b."Facility", s."Payload" -> 'dispatch' ->> 'reference', NULL
        FROM trace.upstream_snapshots AS s
        JOIN trace.batch_records AS b ON b."BatchId" = s."BatchId"
        WHERE s."ResolutionStatus" = 'Resolved' AND s."Payload" -> 'dispatch' ->> 'dispatchedAt' IS NOT NULL

        UNION ALL
        SELECT 'UpstreamSnapshot', concat('screening-', s."Id"),
               (s."Payload" -> 'intake' ->> 'screenedAt')::timestamp AT TIME ZONE 'UTC',
               s."Payload" -> 'intake' ->> 'screenedBy', '{AuditActions.FactoryIntakeScreened}', 'Intake',
               s."BatchId", b."Facility", s."Payload" -> 'dispatch' ->> 'reference', NULL
        FROM trace.upstream_snapshots AS s
        JOIN trace.batch_records AS b ON b."BatchId" = s."BatchId"
        WHERE s."ResolutionStatus" = 'Resolved' AND s."Payload" -> 'intake' ->> 'screenedAt' IS NOT NULL

        UNION ALL
        SELECT 'Traceability', concat('audit-', a."Id"), a."OccurredAt",
               a."Actor", a."Action", NULL,
               CASE WHEN a."EntityType" = '{BatchEntityType}' THEN a."EntityId" END,
               b."Facility",
               a."EntityId",
               a."Details"::text
        FROM trace.audit_entries AS a
        LEFT JOIN trace.batch_records AS b ON a."EntityType" = '{BatchEntityType}' AND b."BatchId" = a."EntityId"
        """;

    private readonly TraceabilityDbContext _db = db;
    private readonly TimeProvider _time = time;

    public async Task<AuditTrailPageDto> SearchAsync(
        AuditTrailFilter filter, int page, CancellationToken cancellationToken = default)
    {
        var matching = filter.Apply(_db.Database.SqlQueryRaw<AuditTrailRow>(ConsolidatedSql));
        var total = await matching.CountAsync(cancellationToken);

        var rows = total == 0
            ? []
            : await matching
                .OrderByDescending(r => r.OccurredAt)
                .ThenBy(r => r.EntryId)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .ToListAsync(cancellationToken);

        return new AuditTrailPageDto
        {
            Items = [.. rows.Select(ToDto)],
            Page = page,
            PageSize = PageSize,
            TotalCount = total,
            TotalPages = (total + PageSize - 1) / PageSize,
            Message = total == 0 ? NoMatchMessage : null,
            Filters = new AuditTrailFiltersDto
            {
                User = filter.User,
                Action = filter.Action,
                From = filter.From,
                To = filter.To,
                BatchId = filter.BatchId,
            },
        };
    }

    public async Task RecordBatchOpenedAsync(
        string action, string batchId, AuditRequester requester, CancellationToken cancellationToken = default)
    {
        _db.AuditEntries.Add(new AuditEntry
        {
            OccurredAt = _time.GetUtcNow().UtcDateTime,
            Actor = Truncate(requester.UserId, 100),
            Action = action,
            EntityType = BatchEntityType,
            EntityId = batchId,
            Details = JsonSerializer.Serialize(new { role = requester.Role }, AuditJson),
            CorrelationId = requester.CorrelationId,
        });
        await _db.SaveChangesAsync(cancellationToken);
    }

    public async Task RecordAdminActionAsync(
        string action, string entityType, string entityId, object? details, AuditRequester requester, CancellationToken cancellationToken = default)
    {
        _db.AuditEntries.Add(new AuditEntry
        {
            OccurredAt = _time.GetUtcNow().UtcDateTime,
            Actor = Truncate(requester.UserId, 100),
            Action = action,
            EntityType = entityType,
            EntityId = Truncate(entityId, 100),
            Details = details is null ? null : JsonSerializer.Serialize(details, AuditJson),
            CorrelationId = requester.CorrelationId,
        });
        await _db.SaveChangesAsync(cancellationToken);
    }

    public static AuditTrailEntryDto ToDto(AuditTrailRow row) => new()
    {
        Id = row.EntryId,
        OccurredAt = DateTime.SpecifyKind(row.OccurredAt, DateTimeKind.Utc),
        User = row.UserId,
        Action = row.Action,
        Checkpoint = row.Checkpoint is null ? null : Enum.Parse<Checkpoint>(row.Checkpoint),
        BatchId = row.BatchId,
        Facility = row.Facility,
        Source = Enum.Parse<AuditSource>(row.Source),
        Reference = row.Reference,
        Details = row.Details is null ? null : JsonDocument.Parse(row.Details).RootElement.Clone(),
    };

    private static string Truncate(string text, int length) => text.Length <= length ? text : text[..length];
}
