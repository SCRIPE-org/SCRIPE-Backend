using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResourceSchedulingBooking.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SchedulableResources_SchedulableResources_PARENTSCHEDULABLERESOURCEID",
                table: "SchedulableResources");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SchedulableResources",
                table: "SchedulableResources");

            migrationBuilder.RenameTable(
                name: "SchedulableResources",
                newName: "SCHEDULABLE_RESOURCES");

            migrationBuilder.RenameColumn(
                name: "UNITCOUNT",
                table: "SCHEDULABLE_RESOURCES",
                newName: "UNIT_COUNT");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "SCHEDULABLE_RESOURCES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PUBLISHEDATUTC",
                table: "SCHEDULABLE_RESOURCES",
                newName: "PUBLISHED_AT_UTC");

            migrationBuilder.RenameColumn(
                name: "PUBLICATIONSTATUS",
                table: "SCHEDULABLE_RESOURCES",
                newName: "PUBLICATION_STATUS");

            migrationBuilder.RenameColumn(
                name: "PARENTSCHEDULABLERESOURCEID",
                table: "SCHEDULABLE_RESOURCES",
                newName: "PARENT_SCHEDULABLE_RESOURCE_ID");

            migrationBuilder.RenameColumn(
                name: "NAMEDUNITLABEL",
                table: "SCHEDULABLE_RESOURCES",
                newName: "NAMED_UNIT_LABEL");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "SCHEDULABLE_RESOURCES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "SCHEDULABLE_RESOURCES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "SCHEDULABLE_RESOURCES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISCOMPOSITE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "IS_COMPOSITE");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "SCHEDULABLE_RESOURCES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FACILITYRESOURCEPROFILEID",
                table: "SCHEDULABLE_RESOURCES",
                newName: "FACILITY_RESOURCE_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "SCHEDULABLE_RESOURCES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "SCHEDULABLE_RESOURCES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "SCHEDULABLE_RESOURCES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "SCHEDULABLE_RESOURCES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "ARCHIVEDATUTC",
                table: "SCHEDULABLE_RESOURCES",
                newName: "ARCHIVED_AT_UTC");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_TENANTID",
                table: "SCHEDULABLE_RESOURCES",
                newName: "IX_SCHEDULABLE_RESOURCES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_PARENTSCHEDULABLERESOURCEID",
                table: "SCHEDULABLE_RESOURCES",
                newName: "IX_SCHEDULABLE_RESOURCES_PARENT_SCHEDULABLE_RESOURCE_ID");

            migrationBuilder.RenameIndex(
                name: "IX_SchedulableResources_FACILITYRESOURCEPROFILEID",
                table: "SCHEDULABLE_RESOURCES",
                newName: "IX_SCHEDULABLE_RESOURCES_FACILITY_RESOURCE_PROFILE_ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SCHEDULABLE_RESOURCES",
                table: "SCHEDULABLE_RESOURCES",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_SCHEDULABLE_RESOURCES_SCHEDULABLE_RESOURCES_PARENT_SCHEDULABLE_RESOURCE_ID",
                table: "SCHEDULABLE_RESOURCES",
                column: "PARENT_SCHEDULABLE_RESOURCE_ID",
                principalTable: "SCHEDULABLE_RESOURCES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SCHEDULABLE_RESOURCES_SCHEDULABLE_RESOURCES_PARENT_SCHEDULABLE_RESOURCE_ID",
                table: "SCHEDULABLE_RESOURCES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SCHEDULABLE_RESOURCES",
                table: "SCHEDULABLE_RESOURCES");

            migrationBuilder.RenameTable(
                name: "SCHEDULABLE_RESOURCES",
                newName: "SchedulableResources");

            migrationBuilder.RenameColumn(
                name: "UNIT_COUNT",
                table: "SchedulableResources",
                newName: "UNITCOUNT");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "SchedulableResources",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PUBLISHED_AT_UTC",
                table: "SchedulableResources",
                newName: "PUBLISHEDATUTC");

            migrationBuilder.RenameColumn(
                name: "PUBLICATION_STATUS",
                table: "SchedulableResources",
                newName: "PUBLICATIONSTATUS");

            migrationBuilder.RenameColumn(
                name: "PARENT_SCHEDULABLE_RESOURCE_ID",
                table: "SchedulableResources",
                newName: "PARENTSCHEDULABLERESOURCEID");

            migrationBuilder.RenameColumn(
                name: "NAMED_UNIT_LABEL",
                table: "SchedulableResources",
                newName: "NAMEDUNITLABEL");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "SchedulableResources",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "SchedulableResources",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "SchedulableResources",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_COMPOSITE",
                table: "SchedulableResources",
                newName: "ISCOMPOSITE");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "SchedulableResources",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FACILITY_RESOURCE_PROFILE_ID",
                table: "SchedulableResources",
                newName: "FACILITYRESOURCEPROFILEID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "SchedulableResources",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "SchedulableResources",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "SchedulableResources",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "SchedulableResources",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "ARCHIVED_AT_UTC",
                table: "SchedulableResources",
                newName: "ARCHIVEDATUTC");

            migrationBuilder.RenameIndex(
                name: "IX_SCHEDULABLE_RESOURCES_TENANT_ID",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_SCHEDULABLE_RESOURCES_PARENT_SCHEDULABLE_RESOURCE_ID",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_PARENTSCHEDULABLERESOURCEID");

            migrationBuilder.RenameIndex(
                name: "IX_SCHEDULABLE_RESOURCES_FACILITY_RESOURCE_PROFILE_ID",
                table: "SchedulableResources",
                newName: "IX_SchedulableResources_FACILITYRESOURCEPROFILEID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SchedulableResources",
                table: "SchedulableResources",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_SchedulableResources_SchedulableResources_PARENTSCHEDULABLERESOURCEID",
                table: "SchedulableResources",
                column: "PARENTSCHEDULABLERESOURCEID",
                principalTable: "SchedulableResources",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
