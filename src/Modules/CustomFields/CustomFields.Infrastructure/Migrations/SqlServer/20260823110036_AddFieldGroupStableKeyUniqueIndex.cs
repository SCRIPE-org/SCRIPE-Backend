using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddFieldGroupStableKeyUniqueIndex type.
    /// </summary>
    public partial class AddFieldGroupStableKeyUniqueIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FieldGroups_TenantId_EntityTypeKey",
                table: "FieldGroups");

            migrationBuilder.CreateIndex(
                name: "IX_FieldGroups_TenantId_EntityTypeKey_StableKey",
                table: "FieldGroups",
                columns: new[] { "TenantId", "EntityTypeKey", "StableKey" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_FieldGroups_TenantId_EntityTypeKey_StableKey",
                table: "FieldGroups");

            migrationBuilder.CreateIndex(
                name: "IX_FieldGroups_TenantId_EntityTypeKey",
                table: "FieldGroups",
                columns: new[] { "TenantId", "EntityTypeKey" });
        }
    }
}
