using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ProcessingService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "processing");

            migrationBuilder.CreateTable(
                name: "mcc_dispatch_traces",
                schema: "processing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Reference = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    BowserRegistration = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    DispatchDate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TotalQuantityLitres = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    DispatchedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastSyncedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    TotalUnloadedKg = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_mcc_dispatch_traces", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "processing",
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
                name: "tanks",
                schema: "processing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CapacityKg = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    RemainingKg = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UpdatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tanks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "processing_runs",
                schema: "processing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DispatchNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    StoringTankId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuantityKg = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    TemperatureC = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    IsTemperatureDeviation = table.Column<bool>(type: "boolean", nullable: false),
                    State = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    QualityTestStatus = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    HoldReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    BatchCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_processing_runs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_processing_runs_tanks_StoringTankId",
                        column: x => x.StoringTankId,
                        principalSchema: "processing",
                        principalTable: "tanks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "tank_temperature_logs",
                schema: "processing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TankId = table.Column<Guid>(type: "uuid", nullable: false),
                    TemperatureC = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    Note = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RecordedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tank_temperature_logs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tank_temperature_logs_tanks_TankId",
                        column: x => x.TankId,
                        principalSchema: "processing",
                        principalTable: "tanks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "processing_run_storing_allocations",
                schema: "processing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProcessingRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    StoringTankId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuantityKg = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_processing_run_storing_allocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_processing_run_storing_allocations_processing_runs_Processi~",
                        column: x => x.ProcessingRunId,
                        principalSchema: "processing",
                        principalTable: "processing_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_processing_run_storing_allocations_tanks_StoringTankId",
                        column: x => x.StoringTankId,
                        principalSchema: "processing",
                        principalTable: "tanks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "processing_stages",
                schema: "processing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProcessingRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    MixingTankId = table.Column<Guid>(type: "uuid", nullable: false),
                    StageType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    StartTimeUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    EndTimeUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    EndTemperatureC = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    IsDeviation = table.Column<bool>(type: "boolean", nullable: false),
                    DurationMinutes = table.Column<int>(type: "integer", nullable: true),
                    CultureAdded = table.Column<bool>(type: "boolean", nullable: false),
                    CultureAddedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_processing_stages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_processing_stages_processing_runs_ProcessingRunId",
                        column: x => x.ProcessingRunId,
                        principalSchema: "processing",
                        principalTable: "processing_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_processing_stages_tanks_MixingTankId",
                        column: x => x.MixingTankId,
                        principalSchema: "processing",
                        principalTable: "tanks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "quality_panels",
                schema: "processing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProcessingRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    DispatchNumber = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    FatPercent = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    RawLactometerReading = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    TemperatureCelsius = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    WaterPercent = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    Snf = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    Ts = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    Ph = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    KqColour = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AlcoholOutcomesJson = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    AlcoholResult = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    SmellOk = table.Column<bool>(type: "boolean", nullable: false),
                    ColourOk = table.Column<bool>(type: "boolean", nullable: false),
                    TasteOk = table.Column<bool>(type: "boolean", nullable: false),
                    Verdict = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FailedParameter = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    FailedValue = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    IsSmellConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    IsTasteConfirmed = table.Column<bool>(type: "boolean", nullable: false),
                    ConfirmedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ConfirmedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quality_panels", x => x.Id);
                    table.ForeignKey(
                        name: "FK_quality_panels_processing_runs_ProcessingRunId",
                        column: x => x.ProcessingRunId,
                        principalSchema: "processing",
                        principalTable: "processing_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tank_allocations",
                schema: "processing",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProcessingRunId = table.Column<Guid>(type: "uuid", nullable: false),
                    SourceStoringTankId = table.Column<Guid>(type: "uuid", nullable: false),
                    DestinationMixingTankId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuantityKg = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    ProductType = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    BatchNumber = table.Column<int>(type: "integer", nullable: false),
                    BatchLetter = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    BatchCode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    AllocatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    OverrideReason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tank_allocations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tank_allocations_processing_runs_ProcessingRunId",
                        column: x => x.ProcessingRunId,
                        principalSchema: "processing",
                        principalTable: "processing_runs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_tank_allocations_tanks_DestinationMixingTankId",
                        column: x => x.DestinationMixingTankId,
                        principalSchema: "processing",
                        principalTable: "tanks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tank_allocations_tanks_SourceStoringTankId",
                        column: x => x.SourceStoringTankId,
                        principalSchema: "processing",
                        principalTable: "tanks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                schema: "processing",
                table: "tanks",
                columns: new[] { "Id", "CapacityKg", "Code", "CreatedAtUtc", "CreatedBy", "Kind", "RemainingKg", "Status", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("11111111-1111-1111-1111-111111111111"), 5000m, "ST-01", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", "Storing", 0m, "Active", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed" },
                    { new Guid("22222222-2222-2222-2222-222222222222"), 5000m, "ST-02", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", "Storing", 0m, "Active", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed" },
                    { new Guid("33333333-3333-3333-3333-333333333333"), 5000m, "ST-03", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", "Storing", 0m, "Active", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed" },
                    { new Guid("44444444-4444-4444-4444-444444444444"), 3000m, "MT-01", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", "Mixing", 0m, "Active", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed" },
                    { new Guid("55555555-5555-5555-5555-555555555555"), 3000m, "MT-02", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", "Mixing", 0m, "Active", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed" },
                    { new Guid("66666666-6666-6666-6666-666666666666"), 3000m, "MT-03", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed", "Mixing", 0m, "Active", new DateTime(2026, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc), "seed" }
                });

            migrationBuilder.CreateIndex(
                name: "ux_mcc_dispatch_traces_reference",
                schema: "processing",
                table: "mcc_dispatch_traces",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_outbox_created",
                schema: "processing",
                table: "outbox_messages",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_status",
                schema: "processing",
                table: "outbox_messages",
                column: "Status");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_status_created",
                schema: "processing",
                table: "outbox_messages",
                columns: new[] { "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_processing_run_storing_allocations_StoringTankId",
                schema: "processing",
                table: "processing_run_storing_allocations",
                column: "StoringTankId");

            migrationBuilder.CreateIndex(
                name: "ix_storing_alloc_run_tank",
                schema: "processing",
                table: "processing_run_storing_allocations",
                columns: new[] { "ProcessingRunId", "StoringTankId" });

            migrationBuilder.CreateIndex(
                name: "IX_processing_runs_StoringTankId",
                schema: "processing",
                table: "processing_runs",
                column: "StoringTankId");

            migrationBuilder.CreateIndex(
                name: "ux_processing_runs_batchcode",
                schema: "processing",
                table: "processing_runs",
                column: "BatchCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_processing_runs_dispatch",
                schema: "processing",
                table: "processing_runs",
                column: "DispatchNumber",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_processing_stages_MixingTankId",
                schema: "processing",
                table: "processing_stages",
                column: "MixingTankId");

            migrationBuilder.CreateIndex(
                name: "IX_processing_stages_ProcessingRunId",
                schema: "processing",
                table: "processing_stages",
                column: "ProcessingRunId");

            migrationBuilder.CreateIndex(
                name: "IX_quality_panels_ProcessingRunId",
                schema: "processing",
                table: "quality_panels",
                column: "ProcessingRunId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_tank_allocations_DestinationMixingTankId",
                schema: "processing",
                table: "tank_allocations",
                column: "DestinationMixingTankId");

            migrationBuilder.CreateIndex(
                name: "IX_tank_allocations_ProcessingRunId",
                schema: "processing",
                table: "tank_allocations",
                column: "ProcessingRunId");

            migrationBuilder.CreateIndex(
                name: "IX_tank_allocations_SourceStoringTankId",
                schema: "processing",
                table: "tank_allocations",
                column: "SourceStoringTankId");

            migrationBuilder.CreateIndex(
                name: "ux_tank_allocations_batchcode",
                schema: "processing",
                table: "tank_allocations",
                column: "BatchCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_tank_allocations_day_product_letter",
                schema: "processing",
                table: "tank_allocations",
                columns: new[] { "BatchNumber", "ProductType", "BatchLetter" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_temp_logs_tank_time",
                schema: "processing",
                table: "tank_temperature_logs",
                columns: new[] { "TankId", "RecordedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "ux_tanks_code",
                schema: "processing",
                table: "tanks",
                column: "Code",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "mcc_dispatch_traces",
                schema: "processing");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "processing");

            migrationBuilder.DropTable(
                name: "processing_run_storing_allocations",
                schema: "processing");

            migrationBuilder.DropTable(
                name: "processing_stages",
                schema: "processing");

            migrationBuilder.DropTable(
                name: "quality_panels",
                schema: "processing");

            migrationBuilder.DropTable(
                name: "tank_allocations",
                schema: "processing");

            migrationBuilder.DropTable(
                name: "tank_temperature_logs",
                schema: "processing");

            migrationBuilder.DropTable(
                name: "processing_runs",
                schema: "processing");

            migrationBuilder.DropTable(
                name: "tanks",
                schema: "processing");
        }
    }
}
