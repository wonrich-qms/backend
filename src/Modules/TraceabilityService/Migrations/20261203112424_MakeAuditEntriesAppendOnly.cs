using Microsoft.EntityFrameworkCore.Migrations;
using TraceabilityService.Api.Infrastructure.Persistence;

#nullable disable

namespace TraceabilityService.Migrations
{
    /// <inheritdoc />
    public partial class MakeAuditEntriesAppendOnly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(AuditEntriesAppendOnly.CreateSql);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(AuditEntriesAppendOnly.DropSql);
        }
    }
}
