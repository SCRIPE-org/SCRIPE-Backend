using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FacilityOperations.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class RenameFacilityResourceUsageTypeToSingular : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Facilities_VenueProfiles_VENUEPROFILEID",
                table: "Facilities");

            migrationBuilder.DropForeignKey(
                name: "FK_FacilityResourceProfiles_Facilities_FACILITYID",
                table: "FacilityResourceProfiles");

            migrationBuilder.DropForeignKey(
                name: "FK_FacilityResourceUsageTypes_FacilityResourceProfiles_FACILITYRESOURCEPROFILEID",
                table: "FacilityResourceUsageTypes");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Facilities",
                table: "Facilities");

            migrationBuilder.DropPrimaryKey(
                name: "PK_VenueProfiles",
                table: "VenueProfiles");

            migrationBuilder.DropIndex(
                name: "IX_VenueProfiles_TENANTID_CODE",
                table: "VenueProfiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FacilityResourceProfiles",
                table: "FacilityResourceProfiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FacilityResourceUsageTypes",
                table: "FacilityResourceUsageTypes");

            migrationBuilder.RenameTable(
                name: "Facilities",
                newName: "FACILITIES");

            migrationBuilder.RenameTable(
                name: "VenueProfiles",
                newName: "VENUE_PROFILES");

            migrationBuilder.RenameTable(
                name: "FacilityResourceProfiles",
                newName: "FACILITY_RESOURCE_PROFILES");

            migrationBuilder.RenameTable(
                name: "FacilityResourceUsageTypes",
                newName: "FACILITY_RESOURCE_USAGE_TYPE");

            migrationBuilder.RenameColumn(
                name: "VENUEPROFILEID",
                table: "FACILITIES",
                newName: "VENUE_PROFILE_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "FACILITIES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "FACILITIES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "FACILITIES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "FACILITIES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "FACILITIES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "FACILITIES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "FACILITIES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "FACILITIES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "FACILITIES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_Facilities_VENUEPROFILEID_CODE",
                table: "FACILITIES",
                newName: "IX_FACILITIES_VENUE_PROFILE_ID_CODE");

            migrationBuilder.RenameIndex(
                name: "IX_Facilities_TENANTID",
                table: "FACILITIES",
                newName: "IX_FACILITIES_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "VENUE_PROFILES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "SITEID",
                table: "VENUE_PROFILES",
                newName: "SITE_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "VENUE_PROFILES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "VENUE_PROFILES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "VENUE_PROFILES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "VENUE_PROFILES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "VENUE_PROFILES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "VENUE_PROFILES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "VENUE_PROFILES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "VENUE_PROFILES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_TENANTID",
                table: "VENUE_PROFILES",
                newName: "IX_VENUE_PROFILES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_SITEID",
                table: "VENUE_PROFILES",
                newName: "IX_VENUE_PROFILES_SITE_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "RESOURCEKINDCODE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "RESOURCE_KIND_CODE");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FACILITYID",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "FACILITY_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceProfiles_TENANTID",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "IX_FACILITY_RESOURCE_PROFILES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceProfiles_FACILITYID_CODE",
                table: "FACILITY_RESOURCE_PROFILES",
                newName: "IX_FACILITY_RESOURCE_PROFILES_FACILITY_ID_CODE");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FACILITIES",
                table: "FACILITIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_VENUE_PROFILES",
                table: "VENUE_PROFILES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FACILITY_RESOURCE_PROFILES",
                table: "FACILITY_RESOURCE_PROFILES",
                column: "ID");

            migrationBuilder.RenameColumn(
                name: "FACILITYRESOURCEPROFILEID",
                table: "FACILITY_RESOURCE_USAGE_TYPE",
                newName: "FACILITY_RESOURCE_PROFILE_ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FACILITY_RESOURCE_USAGE_TYPE",
                table: "FACILITY_RESOURCE_USAGE_TYPE",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_VENUE_PROFILES_TENANT_ID_CODE",
                table: "VENUE_PROFILES",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceUsageTypes_FACILITYRESOURCEPROFILEID_CODE",
                table: "FACILITY_RESOURCE_USAGE_TYPE",
                newName: "IX_FACILITY_RESOURCE_USAGE_TYPE_FACILITY_RESOURCE_PROFILE_ID_CODE");

            migrationBuilder.AddForeignKey(
                name: "FK_FACILITIES_VENUE_PROFILES_VENUE_PROFILE_ID",
                table: "FACILITIES",
                column: "VENUE_PROFILE_ID",
                principalTable: "VENUE_PROFILES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FACILITY_RESOURCE_PROFILES_FACILITIES_FACILITY_ID",
                table: "FACILITY_RESOURCE_PROFILES",
                column: "FACILITY_ID",
                principalTable: "FACILITIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FACILITY_RESOURCE_USAGE_TYPE_FACILITY_RESOURCE_PROFILES_FACILITY_RESOURCE_PROFILE_ID",
                table: "FACILITY_RESOURCE_USAGE_TYPE",
                column: "FACILITY_RESOURCE_PROFILE_ID",
                principalTable: "FACILITY_RESOURCE_PROFILES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FACILITIES_VENUE_PROFILES_VENUE_PROFILE_ID",
                table: "FACILITIES");

            migrationBuilder.DropForeignKey(
                name: "FK_FACILITY_RESOURCE_PROFILES_FACILITIES_FACILITY_ID",
                table: "FACILITY_RESOURCE_PROFILES");

            migrationBuilder.DropForeignKey(
                name: "FK_FACILITY_RESOURCE_USAGE_TYPE_FACILITY_RESOURCE_PROFILES_FACILITY_RESOURCE_PROFILE_ID",
                table: "FACILITY_RESOURCE_USAGE_TYPE");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FACILITIES",
                table: "FACILITIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_VENUE_PROFILES",
                table: "VENUE_PROFILES");

            migrationBuilder.DropIndex(
                name: "IX_VENUE_PROFILES_TENANT_ID_CODE",
                table: "VENUE_PROFILES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FACILITY_RESOURCE_PROFILES",
                table: "FACILITY_RESOURCE_PROFILES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FACILITY_RESOURCE_USAGE_TYPE",
                table: "FACILITY_RESOURCE_USAGE_TYPE");

            migrationBuilder.RenameTable(
                name: "FACILITIES",
                newName: "Facilities");

            migrationBuilder.RenameTable(
                name: "VENUE_PROFILES",
                newName: "VenueProfiles");

            migrationBuilder.RenameTable(
                name: "FACILITY_RESOURCE_PROFILES",
                newName: "FacilityResourceProfiles");

            migrationBuilder.RenameTable(
                name: "FACILITY_RESOURCE_USAGE_TYPE",
                newName: "FacilityResourceUsageTypes");

            migrationBuilder.RenameColumn(
                name: "VENUE_PROFILE_ID",
                table: "Facilities",
                newName: "VENUEPROFILEID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "Facilities",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "Facilities",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "Facilities",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "Facilities",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "Facilities",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "Facilities",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "Facilities",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "Facilities",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "Facilities",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_FACILITIES_VENUE_PROFILE_ID_CODE",
                table: "Facilities",
                newName: "IX_Facilities_VENUEPROFILEID_CODE");

            migrationBuilder.RenameIndex(
                name: "IX_FACILITIES_TENANT_ID",
                table: "Facilities",
                newName: "IX_Facilities_TENANTID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "VenueProfiles",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "SITE_ID",
                table: "VenueProfiles",
                newName: "SITEID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "VenueProfiles",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "VenueProfiles",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "VenueProfiles",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "VenueProfiles",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "VenueProfiles",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "VenueProfiles",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "VenueProfiles",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "VenueProfiles",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_VENUE_PROFILES_TENANT_ID",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_VENUE_PROFILES_SITE_ID",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_SITEID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "FacilityResourceProfiles",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "RESOURCE_KIND_CODE",
                table: "FacilityResourceProfiles",
                newName: "RESOURCEKINDCODE");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "FacilityResourceProfiles",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "FacilityResourceProfiles",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "FacilityResourceProfiles",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "FacilityResourceProfiles",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FACILITY_ID",
                table: "FacilityResourceProfiles",
                newName: "FACILITYID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "FacilityResourceProfiles",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "FacilityResourceProfiles",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "FacilityResourceProfiles",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "FacilityResourceProfiles",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_FACILITY_RESOURCE_PROFILES_TENANT_ID",
                table: "FacilityResourceProfiles",
                newName: "IX_FacilityResourceProfiles_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_FACILITY_RESOURCE_PROFILES_FACILITY_ID_CODE",
                table: "FacilityResourceProfiles",
                newName: "IX_FacilityResourceProfiles_FACILITYID_CODE");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Facilities",
                table: "Facilities",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_VenueProfiles",
                table: "VenueProfiles",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FacilityResourceProfiles",
                table: "FacilityResourceProfiles",
                column: "ID");

            migrationBuilder.RenameColumn(
                name: "FACILITY_RESOURCE_PROFILE_ID",
                table: "FacilityResourceUsageTypes",
                newName: "FACILITYRESOURCEPROFILEID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FacilityResourceUsageTypes",
                table: "FacilityResourceUsageTypes",
                column: "ID");

            migrationBuilder.CreateIndex(
                name: "IX_VenueProfiles_TENANTID_CODE",
                table: "VenueProfiles",
                columns: new[] { "TENANTID", "CODE" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.RenameIndex(
                name: "IX_FACILITY_RESOURCE_USAGE_TYPE_FACILITY_RESOURCE_PROFILE_ID_CODE",
                table: "FacilityResourceUsageTypes",
                newName: "IX_FacilityResourceUsageTypes_FACILITYRESOURCEPROFILEID_CODE");

            migrationBuilder.AddForeignKey(
                name: "FK_Facilities_VenueProfiles_VENUEPROFILEID",
                table: "Facilities",
                column: "VENUEPROFILEID",
                principalTable: "VenueProfiles",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FacilityResourceProfiles_Facilities_FACILITYID",
                table: "FacilityResourceProfiles",
                column: "FACILITYID",
                principalTable: "Facilities",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FacilityResourceUsageTypes_FacilityResourceProfiles_FACILITYRESOURCEPROFILEID",
                table: "FacilityResourceUsageTypes",
                column: "FACILITYRESOURCEPROFILEID",
                principalTable: "FacilityResourceProfiles",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
