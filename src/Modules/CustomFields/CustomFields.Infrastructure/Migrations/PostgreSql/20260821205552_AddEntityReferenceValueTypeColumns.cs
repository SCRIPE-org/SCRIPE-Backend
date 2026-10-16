using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddEntityReferenceValueTypeColumns type.
    /// </summary>
    public partial class AddEntityReferenceValueTypeColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // NOT PART OF THIS WAVE'S CHANGE, and deliberately left in rather than hand-stripped.
            // Commit 7eb11bc3 ("sever the snapshot store from the audit log") changed
            // FieldValueSnapshot from AuditableEntity<Guid> to Entity<Guid> without generating a
            // follow-up migration, so these four columns existed in the last model snapshot but not
            // in the model -- `migrations add` correctly scaffolded the drops into the next migration
            // to run, which happens to be this one. They are kept for two reasons. First, stripping
            // them would leave the columns orphaned forever: this migration's own model snapshot
            // records them as absent, so EF would never scaffold the drop again, and the model would
            // permanently disagree with the database. Second, the drop is not optional -- on SqlServer
            // (and equivalently on the other two providers) CREATED_AT was created NOT NULL with no
            // default, so every INSERT into FIELD_VALUE_SNAPSHOTS against an already-migrated database
            // fails until the column is gone. This migration therefore also repairs that.
            migrationBuilder.DropColumn(
                name: "created_at",
                table: "field_value_snapshots");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "field_value_snapshots");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "field_value_snapshots");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "field_value_snapshots");

            migrationBuilder.AddColumn<Guid>(
                name: "value_target_entity_id",
                table: "entity_field_values",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "value_target_entity_type_key",
                table: "entity_field_values",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "value_target_entity_id",
                table: "custom_field_values",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "value_target_entity_type_key",
                table: "custom_field_values",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_entity_field_values_value_target_entity_type_key_value_targ~",
                table: "entity_field_values",
                columns: new[] { "value_target_entity_type_key", "value_target_entity_id" });

            migrationBuilder.CreateIndex(
                name: "IX_custom_field_values_value_target_entity_type_key_value_targ~",
                table: "custom_field_values",
                columns: new[] { "value_target_entity_type_key", "value_target_entity_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_entity_field_values_value_target_entity_type_key_value_targ~",
                table: "entity_field_values");

            migrationBuilder.DropIndex(
                name: "IX_custom_field_values_value_target_entity_type_key_value_targ~",
                table: "custom_field_values");

            migrationBuilder.DropColumn(
                name: "value_target_entity_id",
                table: "entity_field_values");

            migrationBuilder.DropColumn(
                name: "value_target_entity_type_key",
                table: "entity_field_values");

            migrationBuilder.DropColumn(
                name: "value_target_entity_id",
                table: "custom_field_values");

            migrationBuilder.DropColumn(
                name: "value_target_entity_type_key",
                table: "custom_field_values");

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "field_value_snapshots",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "field_value_snapshots",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "field_value_snapshots",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "field_value_snapshots",
                type: "uuid",
                nullable: true);
        }
    }
}
