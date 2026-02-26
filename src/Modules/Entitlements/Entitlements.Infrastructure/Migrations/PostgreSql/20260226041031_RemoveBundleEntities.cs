using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class RemoveBundleEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BundleFeatureRules");

            migrationBuilder.DropTable(
                name: "BundlePermissionRules");

            migrationBuilder.DropTable(
                name: "EditionBundles");

            migrationBuilder.DropTable(
                name: "Bundles");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Bundles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_by_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    display_name_ar = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    display_name_en = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_retired = table.Column<bool>(type: "boolean", nullable: false),
                    is_system = table.Column<bool>(type: "boolean", nullable: false),
                    modified_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    scope = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bundles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "BundleFeatureRules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    bundle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    feature_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BundleFeatureRules", x => x.id);
                    table.ForeignKey(
                        name: "FK_BundleFeatureRules_Bundles_bundle_id",
                        column: x => x.bundle_id,
                        principalTable: "Bundles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "BundlePermissionRules",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    bundle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    mode = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    permission_code = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BundlePermissionRules", x => x.id);
                    table.ForeignKey(
                        name: "FK_BundlePermissionRules_Bundles_bundle_id",
                        column: x => x.bundle_id,
                        principalTable: "Bundles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EditionBundles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    bundle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    deleted_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EditionBundles", x => x.id);
                    table.ForeignKey(
                        name: "FK_EditionBundles_Bundles_bundle_id",
                        column: x => x.bundle_id,
                        principalTable: "Bundles",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EditionBundles_Editions_edition_id",
                        column: x => x.edition_id,
                        principalTable: "Editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BundleFeatureRules_bundle_id",
                table: "BundleFeatureRules",
                column: "bundle_id");

            migrationBuilder.CreateIndex(
                name: "IX_BundleFeatureRules_bundle_id_feature_name",
                table: "BundleFeatureRules",
                columns: new[] { "bundle_id", "feature_name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BundleFeatureRules_is_deleted",
                table: "BundleFeatureRules",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_BundlePermissionRules_bundle_id",
                table: "BundlePermissionRules",
                column: "bundle_id");

            migrationBuilder.CreateIndex(
                name: "IX_BundlePermissionRules_bundle_id_permission_code",
                table: "BundlePermissionRules",
                columns: new[] { "bundle_id", "permission_code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BundlePermissionRules_is_deleted",
                table: "BundlePermissionRules",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_created_by_tenant_id",
                table: "Bundles",
                column: "created_by_tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_is_deleted",
                table: "Bundles",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_is_retired",
                table: "Bundles",
                column: "is_retired");

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_name",
                table: "Bundles",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bundles_scope",
                table: "Bundles",
                column: "scope");

            migrationBuilder.CreateIndex(
                name: "IX_EditionBundles_bundle_id",
                table: "EditionBundles",
                column: "bundle_id");

            migrationBuilder.CreateIndex(
                name: "IX_EditionBundles_edition_id",
                table: "EditionBundles",
                column: "edition_id");

            migrationBuilder.CreateIndex(
                name: "IX_EditionBundles_edition_id_bundle_id",
                table: "EditionBundles",
                columns: new[] { "edition_id", "bundle_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionBundles_is_deleted",
                table: "EditionBundles",
                column: "is_deleted");
        }
    }
}
