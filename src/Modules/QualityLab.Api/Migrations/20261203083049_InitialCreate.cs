using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace QualityLab.Api.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "lab");

            migrationBuilder.CreateTable(
                name: "audit_entries",
                schema: "lab",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EntityType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    EntityId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Parameter = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    OldValue = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    NewValue = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    UserId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TimestampUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_entries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "batch_work_items",
                schema: "lab",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    DispatchNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ProductLine = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    StoringTankCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    CompletionTimeUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_batch_work_items", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "lab",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Topic = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Key = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    EventType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Payload = table.Column<string>(type: "text", nullable: false),
                    HeadersJson = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ProcessedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RetryCount = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CorrelationId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "spec_thresholds",
                schema: "lab",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductLine = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    MinFatPercent = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    MaxFatPercent = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    MinPh = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    MaxPh = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    MinSnf = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    MinCorrectedClr = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_spec_thresholds", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "chemical_panels",
                schema: "lab",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchWorkItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchCode = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    DispatchNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    ProductLine = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    FatPercent = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    LactometerReading = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    TemperatureCelsius = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    Ph = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    CorrectedClr = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    Snf = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    Ts = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    HasOutOfSpecFlags = table.Column<bool>(type: "boolean", nullable: false),
                    OutOfSpecFlagsJson = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    TestedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsLocked = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chemical_panels", x => x.Id);
                    table.ForeignKey(
                        name: "FK_chemical_panels_batch_work_items_BatchWorkItemId",
                        column: x => x.BatchWorkItemId,
                        principalSchema: "lab",
                        principalTable: "batch_work_items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "determinations",
                schema: "lab",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchWorkItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Result = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    ReasonCodesJson = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    OverrideReason = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    SupersededDeterminationId = table.Column<Guid>(type: "uuid", nullable: true),
                    SupersededById = table.Column<Guid>(type: "uuid", nullable: true),
                    DeterminedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    DeterminedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_determinations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_determinations_batch_work_items_BatchWorkItemId",
                        column: x => x.BatchWorkItemId,
                        principalSchema: "lab",
                        principalTable: "batch_work_items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "sensory_evaluations",
                schema: "lab",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchWorkItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    Taste = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TasteNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Smell = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    SmellNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Colour = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ColourNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Appearance = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AppearanceNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    Texture = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    TextureNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    EvaluatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EvaluatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsLocked = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_sensory_evaluations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_sensory_evaluations_batch_work_items_BatchWorkItemId",
                        column: x => x.BatchWorkItemId,
                        principalSchema: "lab",
                        principalTable: "batch_work_items",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "determination_reason_codes",
                schema: "lab",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DeterminationId = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_determination_reason_codes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_determination_reason_codes_determinations_DeterminationId",
                        column: x => x.DeterminationId,
                        principalSchema: "lab",
                        principalTable: "determinations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "lab",
                table: "spec_thresholds",
                columns: new[] { "Id", "CreatedAtUtc", "MaxFatPercent", "MaxPh", "MinCorrectedClr", "MinFatPercent", "MinPh", "MinSnf", "ProductLine", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("a0000001-0000-0000-0000-000000000001"), new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 8.0m, 6.8m, 26.0m, 3.5m, 6.5m, 8.5m, "FM", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed" },
                    { new Guid("a0000001-0000-0000-0000-000000000002"), new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 8.0m, 6.8m, 26.0m, 3.0m, 6.5m, 8.0m, "FLM", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed" },
                    { new Guid("a0000001-0000-0000-0000-000000000003"), new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 8.0m, 4.6m, null, 3.0m, 4.2m, null, "SY", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed" },
                    { new Guid("a0000001-0000-0000-0000-000000000004"), new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 8.0m, 4.6m, null, 3.0m, 4.2m, null, "SK", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed" },
                    { new Guid("a0000001-0000-0000-0000-000000000005"), new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 6.0m, 4.5m, null, 2.0m, 4.0m, null, "DY", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed" },
                    { new Guid("a0000001-0000-0000-0000-000000000006"), new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), 8.0m, 4.7m, null, 3.0m, 4.3m, null, "CD", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed" }
                });

            migrationBuilder.CreateIndex(
                name: "ix_audit_entity",
                schema: "lab",
                table: "audit_entries",
                columns: new[] { "EntityType", "EntityId" });

            migrationBuilder.CreateIndex(
                name: "ix_batch_work_items_dispatch",
                schema: "lab",
                table: "batch_work_items",
                column: "DispatchNumber");

            migrationBuilder.CreateIndex(
                name: "ix_batch_work_items_product_line",
                schema: "lab",
                table: "batch_work_items",
                column: "ProductLine");

            migrationBuilder.CreateIndex(
                name: "ix_batch_work_items_status",
                schema: "lab",
                table: "batch_work_items",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "ux_batch_work_items_code",
                schema: "lab",
                table: "batch_work_items",
                column: "BatchCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_chemical_panels_batch",
                schema: "lab",
                table: "chemical_panels",
                column: "BatchCode");

            migrationBuilder.CreateIndex(
                name: "ix_chemical_panels_product_line_tested_at",
                schema: "lab",
                table: "chemical_panels",
                columns: new[] { "ProductLine", "TestedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "ix_chemical_panels_tested_at",
                schema: "lab",
                table: "chemical_panels",
                column: "TestedAtUtc");

            migrationBuilder.CreateIndex(
                name: "ux_chemical_panels_batch_version",
                schema: "lab",
                table: "chemical_panels",
                columns: new[] { "BatchWorkItemId", "Version" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_determination_reason_codes_code",
                schema: "lab",
                table: "determination_reason_codes",
                column: "Code");

            migrationBuilder.CreateIndex(
                name: "ux_determination_reason_codes_det_code",
                schema: "lab",
                table: "determination_reason_codes",
                columns: new[] { "DeterminationId", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_determinations_batch",
                schema: "lab",
                table: "determinations",
                column: "BatchWorkItemId");

            migrationBuilder.CreateIndex(
                name: "ix_determinations_batch_active_result",
                schema: "lab",
                table: "determinations",
                columns: new[] { "BatchWorkItemId", "SupersededById", "Result" });

            migrationBuilder.CreateIndex(
                name: "ix_determinations_batchcode",
                schema: "lab",
                table: "determinations",
                column: "BatchCode");

            migrationBuilder.CreateIndex(
                name: "ix_determinations_result",
                schema: "lab",
                table: "determinations",
                column: "Result");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_created",
                schema: "lab",
                table: "outbox_messages",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_status",
                schema: "lab",
                table: "outbox_messages",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_status_created",
                schema: "lab",
                table: "outbox_messages",
                columns: new[] { "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "ux_sensory_evaluations_batch",
                schema: "lab",
                table: "sensory_evaluations",
                column: "BatchWorkItemId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_spec_thresholds_product_line",
                schema: "lab",
                table: "spec_thresholds",
                column: "ProductLine",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "audit_entries",
                schema: "lab");

            migrationBuilder.DropTable(
                name: "chemical_panels",
                schema: "lab");

            migrationBuilder.DropTable(
                name: "determination_reason_codes",
                schema: "lab");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "lab");

            migrationBuilder.DropTable(
                name: "sensory_evaluations",
                schema: "lab");

            migrationBuilder.DropTable(
                name: "spec_thresholds",
                schema: "lab");

            migrationBuilder.DropTable(
                name: "determinations",
                schema: "lab");

            migrationBuilder.DropTable(
                name: "batch_work_items",
                schema: "lab");
        }
    }
}
