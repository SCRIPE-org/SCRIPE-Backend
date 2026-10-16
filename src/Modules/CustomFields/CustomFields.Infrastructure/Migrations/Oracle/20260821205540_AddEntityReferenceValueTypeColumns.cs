using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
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
                name: "CREATED_AT",
                table: "FIELD_VALUE_SNAPSHOTS");

            migrationBuilder.DropColumn(
                name: "CREATED_BY",
                table: "FIELD_VALUE_SNAPSHOTS");

            migrationBuilder.DropColumn(
                name: "MODIFIED_AT",
                table: "FIELD_VALUE_SNAPSHOTS");

            migrationBuilder.DropColumn(
                name: "MODIFIED_BY",
                table: "FIELD_VALUE_SNAPSHOTS");

            migrationBuilder.AddColumn<Guid>(
                name: "VALUE_TARGET_ENTITY_ID",
                table: "ENTITY_FIELD_VALUES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VALUE_TARGET_ENTITY_TYPE_KEY",
                table: "ENTITY_FIELD_VALUES",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VALUE_TARGET_ENTITY_ID",
                table: "CUSTOM_FIELD_VALUES",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VALUE_TARGET_ENTITY_TYPE_KEY",
                table: "CUSTOM_FIELD_VALUES",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ENTITY_FIELD_VALUES_VALUE_TARGET_ENTITY_TYPE_KEY_VALUE_TARGET_ENTITY_ID",
                table: "ENTITY_FIELD_VALUES",
                columns: new[] { "VALUE_TARGET_ENTITY_TYPE_KEY", "VALUE_TARGET_ENTITY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELD_VALUES_VALUE_TARGET_ENTITY_TYPE_KEY_VALUE_TARGET_ENTITY_ID",
                table: "CUSTOM_FIELD_VALUES",
                columns: new[] { "VALUE_TARGET_ENTITY_TYPE_KEY", "VALUE_TARGET_ENTITY_ID" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ENTITY_FIELD_VALUES_VALUE_TARGET_ENTITY_TYPE_KEY_VALUE_TARGET_ENTITY_ID",
                table: "ENTITY_FIELD_VALUES");

            migrationBuilder.DropIndex(
                name: "IX_CUSTOM_FIELD_VALUES_VALUE_TARGET_ENTITY_TYPE_KEY_VALUE_TARGET_ENTITY_ID",
                table: "CUSTOM_FIELD_VALUES");

            migrationBuilder.DropColumn(
                name: "VALUE_TARGET_ENTITY_ID",
                table: "ENTITY_FIELD_VALUES");

            migrationBuilder.DropColumn(
                name: "VALUE_TARGET_ENTITY_TYPE_KEY",
                table: "ENTITY_FIELD_VALUES");

            migrationBuilder.DropColumn(
                name: "VALUE_TARGET_ENTITY_ID",
                table: "CUSTOM_FIELD_VALUES");

            migrationBuilder.DropColumn(
                name: "VALUE_TARGET_ENTITY_TYPE_KEY",
                table: "CUSTOM_FIELD_VALUES");

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATED_AT",
                table: "FIELD_VALUE_SNAPSHOTS",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATED_BY",
                table: "FIELD_VALUE_SNAPSHOTS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIED_AT",
                table: "FIELD_VALUE_SNAPSHOTS",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIED_BY",
                table: "FIELD_VALUE_SNAPSHOTS",
                type: "RAW(16)",
                nullable: true);
        }
    }
}
