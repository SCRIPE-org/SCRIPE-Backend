using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class EditionVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "current_version",
                table: "Editions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "overflow_policy",
                table: "Editions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "Block");

            migrationBuilder.CreateTable(
                name: "EditionVersions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    edition_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    change_notes = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    rollout_strategy = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    status = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    scheduled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    canary_percentage = table.Column<int>(type: "integer", nullable: true),
                    feature_values_json = table.Column<string>(type: "text", nullable: false),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    canceled_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    published_by = table.Column<Guid>(type: "uuid", nullable: true),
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
                    table.PrimaryKey("PK_EditionVersions", x => x.id);
                    table.ForeignKey(
                        name: "FK_EditionVersions_Editions_edition_id",
                        column: x => x.edition_id,
                        principalTable: "Editions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_edition_id_version_number",
                table: "EditionVersions",
                columns: new[] { "edition_id", "version_number" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_is_deleted",
                table: "EditionVersions",
                column: "is_deleted");

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_status",
                table: "EditionVersions",
                column: "status");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EditionVersions");

            migrationBuilder.DropColumn(
                name: "current_version",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "overflow_policy",
                table: "Editions");
        }
    }
}
