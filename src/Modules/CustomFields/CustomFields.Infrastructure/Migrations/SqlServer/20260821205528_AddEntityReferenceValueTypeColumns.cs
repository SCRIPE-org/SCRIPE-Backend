using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.SqlServer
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
                name: "CreatedAt",
                table: "FieldValueSnapshots");

            migrationBuilder.DropColumn(
                name: "CreatedBy",
                table: "FieldValueSnapshots");

            migrationBuilder.DropColumn(
                name: "ModifiedAt",
                table: "FieldValueSnapshots");

            migrationBuilder.DropColumn(
                name: "ModifiedBy",
                table: "FieldValueSnapshots");

            migrationBuilder.AddColumn<Guid>(
                name: "ValueTargetEntityId",
                table: "EntityFieldValues",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ValueTargetEntityTypeKey",
                table: "EntityFieldValues",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ValueTargetEntityId",
                table: "CustomFieldValues",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ValueTargetEntityTypeKey",
                table: "CustomFieldValues",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_EntityFieldValues_ValueTargetEntityTypeKey_ValueTargetEntityId",
                table: "EntityFieldValues",
                columns: new[] { "ValueTargetEntityTypeKey", "ValueTargetEntityId" });

            migrationBuilder.CreateIndex(
                name: "IX_CustomFieldValues_ValueTargetEntityTypeKey_ValueTargetEntityId",
                table: "CustomFieldValues",
                columns: new[] { "ValueTargetEntityTypeKey", "ValueTargetEntityId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EntityFieldValues_ValueTargetEntityTypeKey_ValueTargetEntityId",
                table: "EntityFieldValues");

            migrationBuilder.DropIndex(
                name: "IX_CustomFieldValues_ValueTargetEntityTypeKey_ValueTargetEntityId",
                table: "CustomFieldValues");

            migrationBuilder.DropColumn(
                name: "ValueTargetEntityId",
                table: "EntityFieldValues");

            migrationBuilder.DropColumn(
                name: "ValueTargetEntityTypeKey",
                table: "EntityFieldValues");

            migrationBuilder.DropColumn(
                name: "ValueTargetEntityId",
                table: "CustomFieldValues");

            migrationBuilder.DropColumn(
                name: "ValueTargetEntityTypeKey",
                table: "CustomFieldValues");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "FieldValueSnapshots",
                type: "datetime2",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedBy",
                table: "FieldValueSnapshots",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ModifiedAt",
                table: "FieldValueSnapshots",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ModifiedBy",
                table: "FieldValueSnapshots",
                type: "uniqueidentifier",
                nullable: true);
        }
    }
}
