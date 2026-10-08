using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddApiKeyEnterpriseFields type.
    /// </summary>
    public partial class AddApiKeyEnterpriseFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AlertThresholdPercent",
                table: "ApiKeys",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "BurstAllowancePercent",
                table: "ApiKeys",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "ApiKeys",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "IpWhitelist",
                table: "ApiKeys",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastUsedAt",
                table: "ApiKeys",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastUsedFromIp",
                table: "ApiKeys",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MonthlyQuota",
                table: "ApiKeys",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "QuotaResetDay",
                table: "ApiKeys",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "RateLimitPerMinute",
                table: "ApiKeys",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "TotalFailureHits",
                table: "ApiKeys",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "TotalHits",
                table: "ApiKeys",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "TotalSuccessHits",
                table: "ApiKeys",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "ApiKeyDailyStats",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApiKeyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    TotalHits = table.Column<long>(type: "bigint", nullable: false),
                    SuccessHits = table.Column<long>(type: "bigint", nullable: false),
                    FailureHits = table.Column<long>(type: "bigint", nullable: false),
                    AvgResponseTimeMs = table.Column<double>(type: "float(10)", precision: 10, scale: 2, nullable: false),
                    PeakHitsInHour = table.Column<long>(type: "bigint", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiKeyDailyStats", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApiKeyDailyStats_ApiKeys_ApiKeyId",
                        column: x => x.ApiKeyId,
                        principalTable: "ApiKeys",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApiKeyScopeChangeLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApiKeyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PreviousScopes = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    NewScopes = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ChangedByUserId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ChangedByUserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiKeyScopeChangeLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApiKeyScopeChangeLogs_ApiKeys_ApiKeyId",
                        column: x => x.ApiKeyId,
                        principalTable: "ApiKeys",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApiKeyUsageLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApiKeyId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Endpoint = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    Method = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    StatusCode = table.Column<int>(type: "int", nullable: false),
                    ResponseTimeMs = table.Column<int>(type: "int", nullable: false),
                    IpAddress = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    RequestedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Notes = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiKeyUsageLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ApiKeyUsageLogs_ApiKeys_ApiKeyId",
                        column: x => x.ApiKeyId,
                        principalTable: "ApiKeys",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyDailyStats_ApiKeyId_Date",
                table: "ApiKeyDailyStats",
                columns: new[] { "ApiKeyId", "Date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyDailyStats_Date",
                table: "ApiKeyDailyStats",
                column: "Date");

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyScopeChangeLogs_ApiKeyId_ChangedAt",
                table: "ApiKeyScopeChangeLogs",
                columns: new[] { "ApiKeyId", "ChangedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyUsageLogs_ApiKeyId_RequestedAt",
                table: "ApiKeyUsageLogs",
                columns: new[] { "ApiKeyId", "RequestedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyUsageLogs_RequestedAt",
                table: "ApiKeyUsageLogs",
                column: "RequestedAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApiKeyDailyStats");

            migrationBuilder.DropTable(
                name: "ApiKeyScopeChangeLogs");

            migrationBuilder.DropTable(
                name: "ApiKeyUsageLogs");

            migrationBuilder.DropColumn(
                name: "AlertThresholdPercent",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "BurstAllowancePercent",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "IpWhitelist",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "LastUsedAt",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "LastUsedFromIp",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "MonthlyQuota",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "QuotaResetDay",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "RateLimitPerMinute",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "TotalFailureHits",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "TotalHits",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "TotalSuccessHits",
                table: "ApiKeys");
        }
    }
}
