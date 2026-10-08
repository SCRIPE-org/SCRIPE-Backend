using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.PostgreSql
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
                name: "alert_threshold_percent",
                table: "ApiKeys",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "burst_allowance_percent",
                table: "ApiKeys",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "description",
                table: "ApiKeys",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ip_whitelist",
                table: "ApiKeys",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "last_used_at",
                table: "ApiKeys",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "last_used_from_ip",
                table: "ApiKeys",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "monthly_quota",
                table: "ApiKeys",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "quota_reset_day",
                table: "ApiKeys",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "rate_limit_per_minute",
                table: "ApiKeys",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "total_failure_hits",
                table: "ApiKeys",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "total_hits",
                table: "ApiKeys",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.AddColumn<long>(
                name: "total_success_hits",
                table: "ApiKeys",
                type: "bigint",
                nullable: false,
                defaultValue: 0L);

            migrationBuilder.CreateTable(
                name: "ApiKeyDailyStats",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    api_key_id = table.Column<Guid>(type: "uuid", nullable: false),
                    date = table.Column<DateOnly>(type: "date", nullable: false),
                    total_hits = table.Column<long>(type: "bigint", nullable: false),
                    success_hits = table.Column<long>(type: "bigint", nullable: false),
                    failure_hits = table.Column<long>(type: "bigint", nullable: false),
                    avg_response_time_ms = table.Column<double>(type: "double precision", precision: 10, scale: 2, nullable: false),
                    peak_hits_in_hour = table.Column<long>(type: "bigint", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiKeyDailyStats", x => x.id);
                    table.ForeignKey(
                        name: "FK_ApiKeyDailyStats_ApiKeys_api_key_id",
                        column: x => x.api_key_id,
                        principalTable: "ApiKeys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApiKeyScopeChangeLogs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    api_key_id = table.Column<Guid>(type: "uuid", nullable: false),
                    previous_scopes = table.Column<string>(type: "text", nullable: false),
                    new_scopes = table.Column<string>(type: "text", nullable: false),
                    changed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    changed_by_user_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    changed_by_user_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiKeyScopeChangeLogs", x => x.id);
                    table.ForeignKey(
                        name: "FK_ApiKeyScopeChangeLogs_ApiKeys_api_key_id",
                        column: x => x.api_key_id,
                        principalTable: "ApiKeys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ApiKeyUsageLogs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    api_key_id = table.Column<Guid>(type: "uuid", nullable: false),
                    endpoint = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    method = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    status_code = table.Column<int>(type: "integer", nullable: false),
                    response_time_ms = table.Column<int>(type: "integer", nullable: false),
                    ip_address = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    requested_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiKeyUsageLogs", x => x.id);
                    table.ForeignKey(
                        name: "FK_ApiKeyUsageLogs_ApiKeys_api_key_id",
                        column: x => x.api_key_id,
                        principalTable: "ApiKeys",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyDailyStats_api_key_id_date",
                table: "ApiKeyDailyStats",
                columns: new[] { "api_key_id", "date" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyDailyStats_date",
                table: "ApiKeyDailyStats",
                column: "date");

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyScopeChangeLogs_api_key_id_changed_at",
                table: "ApiKeyScopeChangeLogs",
                columns: new[] { "api_key_id", "changed_at" });

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyUsageLogs_api_key_id_requested_at",
                table: "ApiKeyUsageLogs",
                columns: new[] { "api_key_id", "requested_at" });

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeyUsageLogs_requested_at",
                table: "ApiKeyUsageLogs",
                column: "requested_at");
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
                name: "alert_threshold_percent",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "burst_allowance_percent",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "description",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "ip_whitelist",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "last_used_at",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "last_used_from_ip",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "monthly_quota",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "quota_reset_day",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "rate_limit_per_minute",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "total_failure_hits",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "total_hits",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "total_success_hits",
                table: "ApiKeys");
        }
    }
}
