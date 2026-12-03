using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace TraceabilityService.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "trace");

            migrationBuilder.CreateTable(
                name: "audit_entries",
                schema: "trace",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    Actor = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EntityType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    EntityId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Details = table.Column<string>(type: "jsonb", nullable: true),
                    CorrelationId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_entries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "batch_records",
                schema: "trace",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BatchId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    DispatchRef = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    BatchReference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ProductLine = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Facility = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Completeness = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FirstEventAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastEventAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_batch_records", x => x.Id);
                    table.UniqueConstraint("AK_batch_records_BatchId", x => x.BatchId);
                });

            migrationBuilder.CreateTable(
                name: "daily_quality_aggregates",
                schema: "trace",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    ProductLine = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Facility = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    BatchCount = table.Column<int>(type: "integer", nullable: false),
                    PendingCount = table.Column<int>(type: "integer", nullable: false),
                    ClearedCount = table.Column<int>(type: "integer", nullable: false),
                    FailedCount = table.Column<int>(type: "integer", nullable: false),
                    OnHoldCount = table.Column<int>(type: "integer", nullable: false),
                    DeviationCount = table.Column<int>(type: "integer", nullable: false),
                    MccDeviationCount = table.Column<int>(type: "integer", nullable: false),
                    IntakeDeviationCount = table.Column<int>(type: "integer", nullable: false),
                    ProcessingDeviationCount = table.Column<int>(type: "integer", nullable: false),
                    LabDeviationCount = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_quality_aggregates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "daily_reason_code_aggregates",
                schema: "trace",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    ProductLine = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Facility = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ReasonCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    DeviationCount = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_reason_code_aggregates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "daily_society_aggregates",
                schema: "trace",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    SocietyCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SocietyName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    TotalConsignments = table.Column<int>(type: "integer", nullable: false),
                    AcceptedCount = table.Column<int>(type: "integer", nullable: false),
                    RejectedCount = table.Column<int>(type: "integer", nullable: false),
                    FatPercentTotal = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    SnfTotal = table.Column<decimal>(type: "numeric(12,4)", precision: 12, scale: 4, nullable: false),
                    MarginalCount = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_daily_society_aggregates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "pending_dispatch_events",
                schema: "trace",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DispatchNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    EventType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SourceEventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Topic = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Payload = table.Column<string>(type: "jsonb", nullable: false),
                    ReceivedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pending_dispatch_events", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "processed_messages",
                schema: "trace",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ConsumerGroup = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SourceEventId = table.Column<Guid>(type: "uuid", nullable: false),
                    Topic = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ProcessedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_processed_messages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "timeline_events",
                schema: "trace",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BatchId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Checkpoint = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    EventType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RecordedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    IsDeviation = table.Column<bool>(type: "boolean", nullable: false),
                    Payload = table.Column<string>(type: "jsonb", nullable: false),
                    SourceEventId = table.Column<Guid>(type: "uuid", nullable: false),
                    ContractVersion = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_timeline_events", x => x.Id);
                    table.ForeignKey(
                        name: "FK_timeline_events_batch_records_BatchId",
                        column: x => x.BatchId,
                        principalSchema: "trace",
                        principalTable: "batch_records",
                        principalColumn: "BatchId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "upstream_snapshots",
                schema: "trace",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BatchId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ResolutionStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Payload = table.Column<string>(type: "jsonb", nullable: true),
                    AttemptCount = table.Column<int>(type: "integer", nullable: false),
                    LastAttemptAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ResolvedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailureReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    NextAttemptAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastCorrelationId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_upstream_snapshots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_upstream_snapshots_batch_records_BatchId",
                        column: x => x.BatchId,
                        principalSchema: "trace",
                        principalTable: "batch_records",
                        principalColumn: "BatchId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "deviation_records",
                schema: "trace",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    BatchId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    TimelineEventId = table.Column<long>(type: "bigint", nullable: false),
                    Checkpoint = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    OccurredAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReasonCode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    Parameter = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    ObservedValue = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    Limit = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_deviation_records", x => x.Id);
                    table.ForeignKey(
                        name: "FK_deviation_records_batch_records_BatchId",
                        column: x => x.BatchId,
                        principalSchema: "trace",
                        principalTable: "batch_records",
                        principalColumn: "BatchId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_deviation_records_timeline_events_TimelineEventId",
                        column: x => x.TimelineEventId,
                        principalSchema: "trace",
                        principalTable: "timeline_events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "lab_determinations",
                schema: "trace",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    DeterminationId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Result = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DeterminedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    DeterminedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    SupersedesDeterminationId = table.Column<Guid>(type: "uuid", nullable: true),
                    IsSuperseded = table.Column<bool>(type: "boolean", nullable: false),
                    SupersededAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TimelineEventId = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lab_determinations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_lab_determinations_batch_records_BatchId",
                        column: x => x.BatchId,
                        principalSchema: "trace",
                        principalTable: "batch_records",
                        principalColumn: "BatchId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_lab_determinations_timeline_events_TimelineEventId",
                        column: x => x.TimelineEventId,
                        principalSchema: "trace",
                        principalTable: "timeline_events",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_audit_entries_Actor_OccurredAt",
                schema: "trace",
                table: "audit_entries",
                columns: new[] { "Actor", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_audit_entries_EntityType_EntityId_OccurredAt",
                schema: "trace",
                table: "audit_entries",
                columns: new[] { "EntityType", "EntityId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_audit_entries_OccurredAt",
                schema: "trace",
                table: "audit_entries",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_batch_records_BatchReference",
                schema: "trace",
                table: "batch_records",
                column: "BatchReference");

            migrationBuilder.CreateIndex(
                name: "IX_batch_records_DispatchRef",
                schema: "trace",
                table: "batch_records",
                column: "DispatchRef");

            migrationBuilder.CreateIndex(
                name: "IX_batch_records_Facility_FirstEventAt",
                schema: "trace",
                table: "batch_records",
                columns: new[] { "Facility", "FirstEventAt" });

            migrationBuilder.CreateIndex(
                name: "IX_batch_records_Facility_Status_LastEventAt",
                schema: "trace",
                table: "batch_records",
                columns: new[] { "Facility", "Status", "LastEventAt" });

            migrationBuilder.CreateIndex(
                name: "IX_batch_records_ProductLine_Status",
                schema: "trace",
                table: "batch_records",
                columns: new[] { "ProductLine", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_batch_records_Status_LastEventAt",
                schema: "trace",
                table: "batch_records",
                columns: new[] { "Status", "LastEventAt" });

            migrationBuilder.CreateIndex(
                name: "IX_daily_quality_aggregates_Facility_Date_ProductLine",
                schema: "trace",
                table: "daily_quality_aggregates",
                columns: new[] { "Facility", "Date", "ProductLine" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_daily_reason_code_aggregates_Facility_Date_Line_Reason",
                schema: "trace",
                table: "daily_reason_code_aggregates",
                columns: new[] { "Facility", "Date", "ProductLine", "ReasonCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_daily_society_aggregates_Date_SocietyCode",
                schema: "trace",
                table: "daily_society_aggregates",
                columns: new[] { "Date", "SocietyCode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_deviation_records_BatchId_OccurredAt",
                schema: "trace",
                table: "deviation_records",
                columns: new[] { "BatchId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_deviation_records_OccurredAt_Checkpoint",
                schema: "trace",
                table: "deviation_records",
                columns: new[] { "OccurredAt", "Checkpoint" });

            migrationBuilder.CreateIndex(
                name: "IX_deviation_records_ReasonCode_OccurredAt",
                schema: "trace",
                table: "deviation_records",
                columns: new[] { "ReasonCode", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_deviation_records_TimelineEventId",
                schema: "trace",
                table: "deviation_records",
                column: "TimelineEventId");

            migrationBuilder.CreateIndex(
                name: "IX_lab_determinations_BatchId_DeterminedAt",
                schema: "trace",
                table: "lab_determinations",
                columns: new[] { "BatchId", "DeterminedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_lab_determinations_DeterminationId",
                schema: "trace",
                table: "lab_determinations",
                column: "DeterminationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_lab_determinations_SupersedesDeterminationId",
                schema: "trace",
                table: "lab_determinations",
                column: "SupersedesDeterminationId");

            migrationBuilder.CreateIndex(
                name: "IX_lab_determinations_TimelineEventId",
                schema: "trace",
                table: "lab_determinations",
                column: "TimelineEventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_pending_dispatch_events_DispatchNumber",
                schema: "trace",
                table: "pending_dispatch_events",
                column: "DispatchNumber");

            migrationBuilder.CreateIndex(
                name: "IX_pending_dispatch_events_SourceEventId",
                schema: "trace",
                table: "pending_dispatch_events",
                column: "SourceEventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_processed_messages_ConsumerGroup_SourceEventId",
                schema: "trace",
                table: "processed_messages",
                columns: new[] { "ConsumerGroup", "SourceEventId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_processed_messages_ProcessedAt",
                schema: "trace",
                table: "processed_messages",
                column: "ProcessedAt");

            migrationBuilder.CreateIndex(
                name: "IX_timeline_events_BatchId_OccurredAt",
                schema: "trace",
                table: "timeline_events",
                columns: new[] { "BatchId", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_timeline_events_OccurredAt",
                schema: "trace",
                table: "timeline_events",
                column: "OccurredAt");

            migrationBuilder.CreateIndex(
                name: "IX_timeline_events_RecordedBy_OccurredAt",
                schema: "trace",
                table: "timeline_events",
                columns: new[] { "RecordedBy", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_timeline_events_SourceEventId",
                schema: "trace",
                table: "timeline_events",
                column: "SourceEventId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_upstream_snapshots_BatchId",
                schema: "trace",
                table: "upstream_snapshots",
                column: "BatchId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_upstream_snapshots_ResolutionStatus",
                schema: "trace",
                table: "upstream_snapshots",
                column: "ResolutionStatus");

            migrationBuilder.CreateIndex(
                name: "IX_upstream_snapshots_ResolutionStatus_NextAttemptAt",
                schema: "trace",
                table: "upstream_snapshots",
                columns: new[] { "ResolutionStatus", "NextAttemptAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_entries",
                schema: "trace");

            migrationBuilder.DropTable(
                name: "daily_quality_aggregates",
                schema: "trace");

            migrationBuilder.DropTable(
                name: "daily_reason_code_aggregates",
                schema: "trace");

            migrationBuilder.DropTable(
                name: "daily_society_aggregates",
                schema: "trace");

            migrationBuilder.DropTable(
                name: "deviation_records",
                schema: "trace");

            migrationBuilder.DropTable(
                name: "lab_determinations",
                schema: "trace");

            migrationBuilder.DropTable(
                name: "pending_dispatch_events",
                schema: "trace");

            migrationBuilder.DropTable(
                name: "processed_messages",
                schema: "trace");

            migrationBuilder.DropTable(
                name: "upstream_snapshots",
                schema: "trace");

            migrationBuilder.DropTable(
                name: "timeline_events",
                schema: "trace");

            migrationBuilder.DropTable(
                name: "batch_records",
                schema: "trace");
        }
    }
}
