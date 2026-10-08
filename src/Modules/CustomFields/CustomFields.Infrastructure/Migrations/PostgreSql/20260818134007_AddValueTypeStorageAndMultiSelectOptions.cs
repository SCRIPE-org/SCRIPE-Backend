using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddValueTypeStorageAndMultiSelectOptions type.
    /// </summary>
    public partial class AddValueTypeStorageAndMultiSelectOptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "value_date_only",
                table: "entity_field_values",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "value_long_text",
                table: "entity_field_values",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "value_time_zone_id",
                table: "entity_field_values",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "value_date_only",
                table: "custom_field_values",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "value_long_text",
                table: "custom_field_values",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "value_time_zone_id",
                table: "custom_field_values",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "entity_field_value_options",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    entity_field_value_id = table.Column<Guid>(type: "uuid", nullable: false),
                    field_option_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    option_label_snapshot = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_entity_field_value_options", x => x.id);
                    table.ForeignKey(
                        name: "FK_EntityFieldValueOptions_EntityFieldValueId",
                        column: x => x.entity_field_value_id,
                        principalTable: "entity_field_values",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EntityFieldValueOptions_FieldOptionId",
                        column: x => x.field_option_id,
                        principalTable: "field_options",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_EntityFieldValueId_FieldOptionId",
                table: "entity_field_value_options",
                columns: new[] { "entity_field_value_id", "field_option_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_FieldOptionId",
                table: "entity_field_value_options",
                column: "field_option_id");

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValueOptions_TenantId",
                table: "entity_field_value_options",
                column: "tenant_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "entity_field_value_options");

            migrationBuilder.DropColumn(
                name: "value_date_only",
                table: "entity_field_values");

            migrationBuilder.DropColumn(
                name: "value_long_text",
                table: "entity_field_values");

            migrationBuilder.DropColumn(
                name: "value_time_zone_id",
                table: "entity_field_values");

            migrationBuilder.DropColumn(
                name: "value_date_only",
                table: "custom_field_values");

            migrationBuilder.DropColumn(
                name: "value_long_text",
                table: "custom_field_values");

            migrationBuilder.DropColumn(
                name: "value_time_zone_id",
                table: "custom_field_values");
        }
    }
}
