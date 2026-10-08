using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddOptionSetEntities type.
    /// </summary>
    public partial class AddOptionSetEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "option_set_version_id",
                table: "field_versions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "option_set_item_id",
                table: "field_options",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "option_sets",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    stable_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    label_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    label_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    is_system_managed = table.Column<bool>(type: "boolean", nullable: false),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_option_sets", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "option_set_versions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    option_set_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    published_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    published_by = table.Column<Guid>(type: "uuid", nullable: true),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_option_set_versions", x => x.id);
                    table.ForeignKey(
                        name: "FK_option_set_versions_option_sets_option_set_id",
                        column: x => x.option_set_id,
                        principalTable: "option_sets",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "option_set_items",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    option_set_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    label_en = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    label_ar = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    color = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    icon_key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    concurrency_stamp = table.Column<Guid>(type: "uuid", nullable: false),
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
                    table.PrimaryKey("PK_option_set_items", x => x.id);
                    table.ForeignKey(
                        name: "FK_option_set_items_option_set_versions_option_set_version_id",
                        column: x => x.option_set_version_id,
                        principalTable: "option_set_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_field_versions_option_set_version_id",
                table: "field_versions",
                column: "option_set_version_id");

            migrationBuilder.CreateIndex(
                name: "IX_field_options_field_version_id_option_set_item_id",
                table: "field_options",
                columns: new[] { "field_version_id", "option_set_item_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_field_options_option_set_item_id",
                table: "field_options",
                column: "option_set_item_id");

            migrationBuilder.CreateIndex(
                name: "IX_option_set_items_option_set_version_id_key",
                table: "option_set_items",
                columns: new[] { "option_set_version_id", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_option_set_items_tenant_id",
                table: "option_set_items",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_option_set_versions_option_set_id_status",
                table: "option_set_versions",
                columns: new[] { "option_set_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_option_set_versions_option_set_id_version_number",
                table: "option_set_versions",
                columns: new[] { "option_set_id", "version_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_option_set_versions_tenant_id",
                table: "option_set_versions",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_option_sets_tenant_id",
                table: "option_sets",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_option_sets_tenant_id_stable_key",
                table: "option_sets",
                columns: new[] { "tenant_id", "stable_key" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_field_options_option_set_items_option_set_item_id",
                table: "field_options",
                column: "option_set_item_id",
                principalTable: "option_set_items",
                principalColumn: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_field_versions_option_set_versions_option_set_version_id",
                table: "field_versions",
                column: "option_set_version_id",
                principalTable: "option_set_versions",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_field_options_option_set_items_option_set_item_id",
                table: "field_options");

            migrationBuilder.DropForeignKey(
                name: "FK_field_versions_option_set_versions_option_set_version_id",
                table: "field_versions");

            migrationBuilder.DropTable(
                name: "option_set_items");

            migrationBuilder.DropTable(
                name: "option_set_versions");

            migrationBuilder.DropTable(
                name: "option_sets");

            migrationBuilder.DropIndex(
                name: "IX_field_versions_option_set_version_id",
                table: "field_versions");

            migrationBuilder.DropIndex(
                name: "IX_field_options_field_version_id_option_set_item_id",
                table: "field_options");

            migrationBuilder.DropIndex(
                name: "IX_field_options_option_set_item_id",
                table: "field_options");

            migrationBuilder.DropColumn(
                name: "option_set_version_id",
                table: "field_versions");

            migrationBuilder.DropColumn(
                name: "option_set_item_id",
                table: "field_options");
        }
    }
}
