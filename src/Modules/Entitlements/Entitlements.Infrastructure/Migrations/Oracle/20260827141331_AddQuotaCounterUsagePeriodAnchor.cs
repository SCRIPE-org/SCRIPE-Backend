using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddQuotaCounterUsagePeriodAnchor type.
    /// </summary>
    public partial class AddQuotaCounterUsagePeriodAnchor : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "USAGE_PERIOD_START_UTC",
                table: "QUOTA_COUNTERS",
                type: "TIMESTAMP",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "USAGE_PERIOD_START_UTC",
                table: "QUOTA_COUNTERS");
        }
    }
}
