using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddQuotaCounterNonNegativeCheckConstraints type.
    /// </summary>
    public partial class AddQuotaCounterNonNegativeCheckConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddCheckConstraint(
                name: "CK_QuotaCounters_Reserved_NonNegative",
                table: "quota_counters",
                sql: "\"reserved\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_QuotaCounters_Used_NonNegative",
                table: "quota_counters",
                sql: "\"used\" >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_QuotaCounters_Reserved_NonNegative",
                table: "quota_counters");

            migrationBuilder.DropCheckConstraint(
                name: "CK_QuotaCounters_Used_NonNegative",
                table: "quota_counters");
        }
    }
}
