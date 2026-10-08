using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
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
                name: "PK_CustomFields",
                table: "CustomFields");

            migrationBuilder.DropIndex(
                name: "IX_CustomFields_TENANTID_ENTITYTYPEKEY_KEY",
                table: "CustomFields");

            migrationBuilder.RenameTable(
                name: "CustomFields",
                newName: "CUSTOM_FIELDS");

            migrationBuilder.RenameColumn(
                name: "VALUETYPE",
                table: "CUSTOM_FIELDS",
                newName: "VALUE_TYPE");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "CUSTOM_FIELDS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SORTORDER",
                table: "CUSTOM_FIELDS",
                newName: "SORT_ORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "CUSTOM_FIELDS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "CUSTOM_FIELDS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LABELEN",
                table: "CUSTOM_FIELDS",
                newName: "LABEL_EN");

            migrationBuilder.RenameColumn(
                name: "LABELAR",
                table: "CUSTOM_FIELDS",
                newName: "LABEL_AR");

            migrationBuilder.RenameColumn(
                name: "ISREQUIRED",
                table: "CUSTOM_FIELDS",
                newName: "IS_REQUIRED");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "CUSTOM_FIELDS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "CUSTOM_FIELDS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "ENTITYTYPEKEY",
                table: "CUSTOM_FIELDS",
                newName: "ENTITY_TYPE_KEY");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "CUSTOM_FIELDS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "CUSTOM_FIELDS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "CUSTOM_FIELDS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "CUSTOM_FIELDS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_CustomFields_TENANTID",
                table: "CUSTOM_FIELDS",
                newName: "IX_CUSTOM_FIELDS_TENANT_ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CUSTOM_FIELDS",
                table: "CUSTOM_FIELDS",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOM_FIELDS_TENANT_ID_ENTITY_TYPE_KEY_KEY",
                table: "CUSTOM_FIELDS",
                columns: new[] { "TENANT_ID", "ENTITY_TYPE_KEY", "KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_CUSTOM_FIELDS",
                table: "CUSTOM_FIELDS");

            migrationBuilder.DropIndex(
                name: "IX_CUSTOM_FIELDS_TENANT_ID_ENTITY_TYPE_KEY_KEY",
                table: "CUSTOM_FIELDS");

            migrationBuilder.RenameTable(
                name: "CUSTOM_FIELDS",
                newName: "CustomFields");

            migrationBuilder.RenameColumn(
                name: "VALUE_TYPE",
                table: "CustomFields",
                newName: "VALUETYPE");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "CustomFields",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SORT_ORDER",
                table: "CustomFields",
                newName: "SORTORDER");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "CustomFields",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "CustomFields",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LABEL_EN",
                table: "CustomFields",
                newName: "LABELEN");

            migrationBuilder.RenameColumn(
                name: "LABEL_AR",
                table: "CustomFields",
                newName: "LABELAR");

            migrationBuilder.RenameColumn(
                name: "IS_REQUIRED",
                table: "CustomFields",
                newName: "ISREQUIRED");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "CustomFields",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "CustomFields",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "ENTITY_TYPE_KEY",
                table: "CustomFields",
                newName: "ENTITYTYPEKEY");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "CustomFields",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "CustomFields",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "CustomFields",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "CustomFields",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_CUSTOM_FIELDS_TENANT_ID",
                table: "CustomFields",
                newName: "IX_CustomFields_TENANTID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CustomFields",
                table: "CustomFields",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_CustomFields_TENANTID_ENTITYTYPEKEY_KEY",
                table: "CustomFields",
                columns: new[] { "TENANTID", "ENTITYTYPEKEY", "KEY" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");
        }
    }
}
