namespace TraceabilityService.Api.Infrastructure.Persistence;

/// <summary>
/// SCRUM-138: audit_entries is append-only at the database, whatever the client. Its triggers
/// refuse an UPDATE, a DELETE or a TRUNCATE with an error (SQLSTATE P0001) that says so; DROP
/// needs privileges the app has no reason to use. The MakeAuditEntriesAppendOnly migration runs
/// <see cref="CreateSql"/> in Up and <see cref="DropSql"/> in Down. TraceabilityDbContext
/// refuses the same changes before they reach the database.
/// </summary>
public static class AuditEntriesAppendOnly
{
    public const string Function = "audit_entries_append_only";
    public const string NoUpdateTrigger = "audit_entries_no_update";
    public const string NoDeleteTrigger = "audit_entries_no_delete";
    public const string NoTruncateTrigger = "audit_entries_no_truncate";

    private const string Table = $"{TraceabilityDbContext.Schema}.audit_entries";
    private const string QualifiedFunction = $"{TraceabilityDbContext.Schema}.{Function}";

    public const string CreateSql = $"""
        CREATE OR REPLACE FUNCTION {QualifiedFunction}() RETURNS trigger
        LANGUAGE plpgsql AS $fn$
        BEGIN
            RAISE EXCEPTION 'audit_entries is append-only: %', CASE TG_OP
                WHEN 'UPDATE' THEN 'an entry cannot be changed.'
                WHEN 'DELETE' THEN 'an entry cannot be deleted.'
                ELSE 'its entries cannot be removed.'
            END;
        END;
        $fn$;

        CREATE OR REPLACE TRIGGER {NoUpdateTrigger} BEFORE UPDATE ON {Table}
            FOR EACH ROW EXECUTE FUNCTION {QualifiedFunction}();

        CREATE OR REPLACE TRIGGER {NoDeleteTrigger} BEFORE DELETE ON {Table}
            FOR EACH ROW EXECUTE FUNCTION {QualifiedFunction}();

        CREATE OR REPLACE TRIGGER {NoTruncateTrigger} BEFORE TRUNCATE ON {Table}
            FOR EACH STATEMENT EXECUTE FUNCTION {QualifiedFunction}();
        """;

    public const string DropSql = $"""
        DROP TRIGGER IF EXISTS {NoTruncateTrigger} ON {Table};
        DROP TRIGGER IF EXISTS {NoDeleteTrigger} ON {Table};
        DROP TRIGGER IF EXISTS {NoUpdateTrigger} ON {Table};
        DROP FUNCTION IF EXISTS {QualifiedFunction}();
        """;
}
