using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkManagement.Infrastructure.Migrations.Oracle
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
                newName: "WORK_ITEMS");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "WORK_ITEMS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "OWNERENTITYTYPEKEY",
                table: "WORK_ITEMS",
                newName: "OWNER_ENTITY_TYPE_KEY");

            migrationBuilder.RenameColumn(
                name: "OWNERENTITYID",
                table: "WORK_ITEMS",
                newName: "OWNER_ENTITY_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "WORK_ITEMS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "WORK_ITEMS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "WORK_ITEMS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "WORK_ITEMS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DUEAT",
                table: "WORK_ITEMS",
                newName: "DUE_AT");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "WORK_ITEMS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "WORK_ITEMS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "WORK_ITEMS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "WORK_ITEMS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "COMPLETEDAT",
                table: "WORK_ITEMS",
                newName: "COMPLETED_AT");

            migrationBuilder.RenameColumn(
                name: "ASSIGNEDTOID",
                table: "WORK_ITEMS",
                newName: "ASSIGNED_TO_ID");

            migrationBuilder.RenameIndex(
                name: "IX_WorkItems_TENANTID",
                table: "WORK_ITEMS",
                newName: "IX_WORK_ITEMS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_WorkItems_OWNERENTITYTYPEKEY_OWNERENTITYID",
                table: "WORK_ITEMS",
                newName: "IX_WORK_ITEMS_OWNER_ENTITY_TYPE_KEY_OWNER_ENTITY_ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WORK_ITEMS",
                table: "WORK_ITEMS",
                column: "ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_WORK_ITEMS",
                table: "WORK_ITEMS");

            migrationBuilder.RenameTable(
                name: "WORK_ITEMS",
                newName: "WorkItems");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "WorkItems",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "OWNER_ENTITY_TYPE_KEY",
                table: "WorkItems",
                newName: "OWNERENTITYTYPEKEY");

            migrationBuilder.RenameColumn(
                name: "OWNER_ENTITY_ID",
                table: "WorkItems",
                newName: "OWNERENTITYID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "WorkItems",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "WorkItems",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "WorkItems",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "WorkItems",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DUE_AT",
                table: "WorkItems",
                newName: "DUEAT");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "WorkItems",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "WorkItems",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "WorkItems",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "WorkItems",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "COMPLETED_AT",
                table: "WorkItems",
                newName: "COMPLETEDAT");

            migrationBuilder.RenameColumn(
                name: "ASSIGNED_TO_ID",
                table: "WorkItems",
                newName: "ASSIGNEDTOID");

            migrationBuilder.RenameIndex(
                name: "IX_WORK_ITEMS_TENANT_ID",
                table: "WorkItems",
                newName: "IX_WorkItems_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_WORK_ITEMS_OWNER_ENTITY_TYPE_KEY_OWNER_ENTITY_ID",
                table: "WorkItems",
                newName: "IX_WorkItems_OWNERENTITYTYPEKEY_OWNERENTITYID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_WorkItems",
                table: "WorkItems",
                column: "ID");
        }
    }
}
