using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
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
                table: "QUOTA_COUNTERS",
                sql: "\"RESERVED\" >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_QuotaCounters_Used_NonNegative",
                table: "QUOTA_COUNTERS",
                sql: "\"USED\" >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_QuotaCounters_Reserved_NonNegative",
                table: "QUOTA_COUNTERS");

            migrationBuilder.DropCheckConstraint(
                name: "CK_QuotaCounters_Used_NonNegative",
                table: "QUOTA_COUNTERS");
        }
    }
}
