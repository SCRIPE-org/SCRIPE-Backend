using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class DashboardPresets : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "dashboard_presets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    slug = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    theme_data_json = table.Column<string>(type: "character varying(50000)", maxLength: 50000, nullable: true),
                    accent_color = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    preview_image_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_by_admin_id = table.Column<Guid>(type: "uuid", nullable: true),
                    display_order = table.Column<int>(type: "integer", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    tags_json = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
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
                    table.PrimaryKey("PK_dashboard_presets", x => x.id);
                    table.ForeignKey(
                        name: "FK_dashboard_presets_tenants_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "tenants",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_category",
                table: "dashboard_presets",
                column: "category");

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_is_deleted",
                table: "dashboard_presets",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_is_system",
                table: "dashboard_presets",
                column: "is_system");

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_slug",
                table: "dashboard_presets",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_tenant_id",
                table: "dashboard_presets",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_dashboard_presets_tenant_id_is_deleted_is_active",
                table: "dashboard_presets",
                columns: new[] { "tenant_id", "is_deleted", "is_active" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "dashboard_presets");
        }
    }
}
