using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkManagement.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the SnakeCaseNamingConventionCatchup type.
    /// </summary>
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_WorkItems",
                table: "WorkItems");

            migrationBuilder.RenameTable(
                name: "WorkItems",
                newName: "work_items");

            migrationBuilder.RenameIndex(
                name: "IX_WorkItems_tenant_id",
                table: "work_items",
                newName: "IX_work_items_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_WorkItems_owner_entity_type_key_owner_entity_id",
                table: "work_items",
                newName: "IX_work_items_owner_entity_type_key_owner_entity_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_work_items",
                table: "work_items",
                column: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_work_items",
                table: "work_items");

            migrationBuilder.RenameTable(
                name: "work_items",
                newName: "WorkItems");

            migrationBuilder.RenameIndex(
                name: "IX_work_items_tenant_id",
                table: "WorkItems",
                newName: "IX_WorkItems_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_work_items_owner_entity_type_key_owner_entity_id",
                table: "WorkItems",
                newName: "IX_WorkItems_owner_entity_type_key_owner_entity_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WorkItems",
                table: "WorkItems",
                column: "id");
        }
    }
}
