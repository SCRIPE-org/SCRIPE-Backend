using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddRevenueAnalytics : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AnalyticsReportPreferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Cadence = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    IncludeTenantBreakdown = table.Column<bool>(type: "bit", nullable: false),
                    IncludeCohortAnalysis = table.Column<bool>(type: "bit", nullable: false),
                    IncludeHealthScores = table.Column<bool>(type: "bit", nullable: false),
                    IncludeForecasting = table.Column<bool>(type: "bit", nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    LastSentAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalyticsReportPreferences", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AnalyticsSnapshots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Month = table.Column<DateTime>(type: "datetime2", nullable: false),
                    MrrStart = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MrrEnd = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MrrNew = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MrrExpansion = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MrrContraction = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MrrChurn = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MrrReactivation = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ActiveSubscriptions = table.Column<int>(type: "int", nullable: false),
                    NewSubscriptions = table.Column<int>(type: "int", nullable: false),
                    ChurnedSubscriptions = table.Column<int>(type: "int", nullable: false),
                    TrialSubscriptions = table.Column<int>(type: "int", nullable: false),
                    TrialConversions = table.Column<int>(type: "int", nullable: false),
                    TotalRevenue = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Arpu = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    AdminLoginCount = table.Column<int>(type: "int", nullable: false),
                    UserLoginCount = table.Column<int>(type: "int", nullable: false),
                    ActiveUserCount = table.Column<int>(type: "int", nullable: false),
                    TotalUserCount = table.Column<int>(type: "int", nullable: false),
                    ApiCallCount = table.Column<int>(type: "int", nullable: false),
                    HealthScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    PreviousHealthScore = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    AtRiskNotified = table.Column<bool>(type: "bit", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ModifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ModifiedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalyticsSnapshots", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_AdminId",
                table: "AnalyticsReportPreferences",
                column: "AdminId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_Cadence",
                table: "AnalyticsReportPreferences",
                column: "Cadence");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_IsDeleted",
                table: "AnalyticsReportPreferences",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_HealthScore",
                table: "AnalyticsSnapshots",
                column: "HealthScore");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_IsDeleted",
                table: "AnalyticsSnapshots",
                column: "IsDeleted");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_Month",
                table: "AnalyticsSnapshots",
                column: "Month");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_TenantId",
                table: "AnalyticsSnapshots",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_TenantId_Month",
                table: "AnalyticsSnapshots",
                columns: new[] { "TenantId", "Month" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnalyticsReportPreferences");

            migrationBuilder.DropTable(
                name: "AnalyticsSnapshots");
        }
    }
}
