using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddQuotaCounterTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "QuotaCounters",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resource_type = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    used = table.Column<int>(type: "integer", nullable: false),
                    reserved = table.Column<int>(type: "integer", nullable: false),
                    max = table.Column<int>(type: "integer", nullable: false),
                    pool_root_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    pool_max = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuotaCounters", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_is_deleted",
                table: "QuotaCounters",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_pool_root_tenant_id",
                table: "QuotaCounters",
                column: "pool_root_tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_pool_root_tenant_id_resource_type_is_deleted",
                table: "QuotaCounters",
                columns: new[] { "pool_root_tenant_id", "resource_type", "is_deleted" });

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_tenant_id",
                table: "QuotaCounters",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_tenant_id_resource_type",
                table: "QuotaCounters",
                columns: new[] { "tenant_id", "resource_type" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QuotaCounters");
        }
    }
}
