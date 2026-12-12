using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace MccIntakeService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "intake");

            migrationBuilder.CreateTable(
                name: "chilling_tanks",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    CapacityLitres = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    FillNumber = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    LastClosedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false, defaultValue: 0)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chilling_tanks", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "dispatch_notes",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Reference = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    BowserRegistration = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    DriverName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    DispatchedAtLocal = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    DispatchDate = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalQuantityLitres = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    FatPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Snf = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    KqColour = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    StabilityGrade = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    TemperatureCelsius = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Remarks = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    DispatchedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dispatch_notes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MilkCollectionCenters",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Code = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Location = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ContactNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MilkCollectionCenters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Topic = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    EventType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Payload = table.Column<string>(type: "text", nullable: false),
                    HeadersJson = table.Column<string>(type: "text", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ProcessedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    RetryCount = table.Column<int>(type: "integer", nullable: false),
                    LastError = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CorrelationId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "societies",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    CanLabelPrefix = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    ContactPerson = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    ContactNumber = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_societies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "synced_records",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientRecordId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Kind = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ResultReference = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    SyncedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    SyncedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_synced_records", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "tank_temperature_readings",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TankId = table.Column<Guid>(type: "uuid", nullable: false),
                    FillNumber = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    Celsius = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    RecordedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    RecordedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ReadingDate = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tank_temperature_readings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tank_temperature_readings_chilling_tanks_TankId",
                        column: x => x.TankId,
                        principalSchema: "intake",
                        principalTable: "chilling_tanks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "arrival_screenings",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DispatchNoteId = table.Column<Guid>(type: "uuid", nullable: false),
                    ArrivedAtLocal = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ArrivalDate = table.Column<DateOnly>(type: "date", nullable: false),
                    SmellPassed = table.Column<bool>(type: "boolean", nullable: false),
                    ColourPassed = table.Column<bool>(type: "boolean", nullable: false),
                    TemperaturePassed = table.Column<bool>(type: "boolean", nullable: false),
                    TemperatureCelsius = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FailedParameters = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ScreenedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    ScreenedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_arrival_screenings", x => x.Id);
                    table.ForeignKey(
                        name: "FK_arrival_screenings_dispatch_notes_DispatchNoteId",
                        column: x => x.DispatchNoteId,
                        principalSchema: "intake",
                        principalTable: "dispatch_notes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "dispatch_sources",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DispatchNoteId = table.Column<Guid>(type: "uuid", nullable: false),
                    TankId = table.Column<Guid>(type: "uuid", nullable: false),
                    FillNumber = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    QuantityLitres = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_dispatch_sources", x => x.Id);
                    table.ForeignKey(
                        name: "FK_dispatch_sources_chilling_tanks_TankId",
                        column: x => x.TankId,
                        principalSchema: "intake",
                        principalTable: "chilling_tanks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_dispatch_sources_dispatch_notes_DispatchNoteId",
                        column: x => x.DispatchNoteId,
                        principalSchema: "intake",
                        principalTable: "dispatch_notes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "consignments",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Reference = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    SocietyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ArrivalAtLocal = table.Column<DateTime>(type: "timestamp without time zone", nullable: false),
                    ArrivalDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    TotalQuantityKg = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    TotalQuantityLitres = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    RegisteredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RegisteredBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_consignments_societies_SocietyId",
                        column: x => x.SocietyId,
                        principalSchema: "intake",
                        principalTable: "societies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "batches",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Reference = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ArrivalScreeningId = table.Column<Guid>(type: "uuid", nullable: false),
                    DispatchNoteId = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchDate = table.Column<DateOnly>(type: "date", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_batches", x => x.Id);
                    table.ForeignKey(
                        name: "FK_batches_arrival_screenings_ArrivalScreeningId",
                        column: x => x.ArrivalScreeningId,
                        principalSchema: "intake",
                        principalTable: "arrival_screenings",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_batches_dispatch_notes_DispatchNoteId",
                        column: x => x.DispatchNoteId,
                        principalSchema: "intake",
                        principalTable: "dispatch_notes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "consignment_cans",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConsignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    CanLabel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CanNumber = table.Column<int>(type: "integer", nullable: false),
                    QuantityKg = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consignment_cans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_consignment_cans_consignments_ConsignmentId",
                        column: x => x.ConsignmentId,
                        principalSchema: "intake",
                        principalTable: "consignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "quality_tests",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ConsignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    FatPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    RawLactometerReading = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    TemperatureCelsius = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    WaterPercent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    KqColour = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SmellOk = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    ColourOk = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    TasteOk = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    CorrectedClr = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    Snf = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    TotalSolids = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    StabilityGrade = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    PassedAlcoholAt = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Verdict = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FailedParameter = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    FailedValue = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    TestedBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    TestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quality_tests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_quality_tests_consignments_ConsignmentId",
                        column: x => x.ConsignmentId,
                        principalSchema: "intake",
                        principalTable: "consignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "tank_pours",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TankId = table.Column<Guid>(type: "uuid", nullable: false),
                    FillNumber = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    ConsignmentId = table.Column<Guid>(type: "uuid", nullable: false),
                    QuantityLitres = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    QuantityKg = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    PouredBy = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    PouredAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    PourDate = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tank_pours", x => x.Id);
                    table.ForeignKey(
                        name: "FK_tank_pours_chilling_tanks_TankId",
                        column: x => x.TankId,
                        principalSchema: "intake",
                        principalTable: "chilling_tanks",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_tank_pours_consignments_ConsignmentId",
                        column: x => x.ConsignmentId,
                        principalSchema: "intake",
                        principalTable: "consignments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "quality_test_alcohol_stages",
                schema: "intake",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    QualityTestId = table.Column<Guid>(type: "uuid", nullable: false),
                    Order = table.Column<int>(type: "integer", nullable: false),
                    Stage = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quality_test_alcohol_stages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_quality_test_alcohol_stages_quality_tests_QualityTestId",
                        column: x => x.QualityTestId,
                        principalSchema: "intake",
                        principalTable: "quality_tests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                schema: "intake",
                table: "chilling_tanks",
                columns: new[] { "Id", "CapacityLitres", "Code", "FillNumber", "LastClosedAtUtc", "Name" },
                values: new object[,]
                {
                    { new Guid("9a1c2b30-0001-4d5e-8f60-000000000001"), 5000m, "T1", 1, null, "Chilling Tank 1" },
                    { new Guid("9a1c2b30-0002-4d5e-8f60-000000000002"), 5000m, "T2", 1, null, "Chilling Tank 2" },
                    { new Guid("9a1c2b30-0003-4d5e-8f60-000000000003"), 3000m, "T3", 1, null, "Chilling Tank 3" }
                });

            migrationBuilder.InsertData(
                schema: "intake",
                table: "societies",
                columns: new[] { "Id", "CanLabelPrefix", "Code", "ContactNumber", "ContactPerson", "IsActive", "Name" },
                values: new object[,]
                {
                    { new Guid("6f0f6f1a-0001-4a2b-9c3d-000000000001"), "KC", "KC", "+94 81 222 3344", "Sunil Perera", true, "Kandy Co-operative Dairy Society" },
                    { new Guid("6f0f6f1a-0002-4a2b-9c3d-000000000002"), "MT", "MT", "+94 66 222 5566", "Kamala Ranasinghe", true, "Matale Farmers' Milk Society" },
                    { new Guid("6f0f6f1a-0003-4a2b-9c3d-000000000003"), "NW", "NW", "+94 52 222 7788", "Ravi Kumar", true, "Nuwara Eliya Highland Society" },
                    { new Guid("6f0f6f1a-0004-4a2b-9c3d-000000000004"), "BD", "BD", "+94 55 222 9900", "Anoma Jayasuriya", true, "Badulla Uva Milk Society" }
                });

            migrationBuilder.CreateIndex(
                name: "ux_arrival_screenings_dispatch_note",
                schema: "intake",
                table: "arrival_screenings",
                column: "DispatchNoteId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_batches_ArrivalScreeningId",
                schema: "intake",
                table: "batches",
                column: "ArrivalScreeningId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_batches_date",
                schema: "intake",
                table: "batches",
                column: "BatchDate");

            migrationBuilder.CreateIndex(
                name: "ux_batches_dispatch_note",
                schema: "intake",
                table: "batches",
                column: "DispatchNoteId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_batches_reference",
                schema: "intake",
                table: "batches",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_chilling_tanks_code",
                schema: "intake",
                table: "chilling_tanks",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_consignment_cans_consignment_can_number",
                schema: "intake",
                table: "consignment_cans",
                columns: new[] { "ConsignmentId", "CanNumber" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_consignments_society_arrival_date",
                schema: "intake",
                table: "consignments",
                columns: new[] { "SocietyId", "ArrivalDate" });

            migrationBuilder.CreateIndex(
                name: "ux_consignments_reference",
                schema: "intake",
                table: "consignments",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_dispatch_notes_date",
                schema: "intake",
                table: "dispatch_notes",
                column: "DispatchDate");

            migrationBuilder.CreateIndex(
                name: "ux_dispatch_notes_reference",
                schema: "intake",
                table: "dispatch_notes",
                column: "Reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_dispatch_sources_tank_fill",
                schema: "intake",
                table: "dispatch_sources",
                columns: new[] { "TankId", "FillNumber" });

            migrationBuilder.CreateIndex(
                name: "ux_dispatch_sources_note_tank",
                schema: "intake",
                table: "dispatch_sources",
                columns: new[] { "DispatchNoteId", "TankId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MilkCollectionCenters_Code",
                schema: "intake",
                table: "MilkCollectionCenters",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_outbox_messages_status_created",
                schema: "intake",
                table: "outbox_messages",
                columns: new[] { "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "ux_quality_test_alcohol_stages_order",
                schema: "intake",
                table: "quality_test_alcohol_stages",
                columns: new[] { "QualityTestId", "Order" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_quality_tests_consignment",
                schema: "intake",
                table: "quality_tests",
                column: "ConsignmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_societies_code",
                schema: "intake",
                table: "societies",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_synced_records_client_record",
                schema: "intake",
                table: "synced_records",
                column: "ClientRecordId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tank_pours_tank_date",
                schema: "intake",
                table: "tank_pours",
                columns: new[] { "TankId", "PourDate" });

            migrationBuilder.CreateIndex(
                name: "ix_tank_pours_tank_fill",
                schema: "intake",
                table: "tank_pours",
                columns: new[] { "TankId", "FillNumber" });

            migrationBuilder.CreateIndex(
                name: "ux_tank_pours_consignment",
                schema: "intake",
                table: "tank_pours",
                column: "ConsignmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_tank_temperature_readings_tank_time",
                schema: "intake",
                table: "tank_temperature_readings",
                columns: new[] { "TankId", "RecordedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "batches",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "consignment_cans",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "dispatch_sources",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "MilkCollectionCenters",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "outbox_messages",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "quality_test_alcohol_stages",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "synced_records",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "tank_pours",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "tank_temperature_readings",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "arrival_screenings",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "quality_tests",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "chilling_tanks",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "dispatch_notes",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "consignments",
                schema: "intake");

            migrationBuilder.DropTable(
                name: "societies",
                schema: "intake");
        }
    }
}
