using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace FacilityOperations.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class RenameFacilityResourceUsageTypeToSingular : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Facilities_VenueProfiles_venue_profile_id",
                table: "Facilities");

            migrationBuilder.DropForeignKey(
                name: "FK_FacilityResourceProfiles_Facilities_facility_id",
                table: "FacilityResourceProfiles");

            migrationBuilder.DropForeignKey(
                name: "FK_FacilityResourceUsageTypes_FacilityResourceProfiles_facilit~",
                table: "FacilityResourceUsageTypes");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Facilities",
                table: "Facilities");

            migrationBuilder.DropPrimaryKey(
                name: "PK_VenueProfiles",
                table: "VenueProfiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FacilityResourceProfiles",
                table: "FacilityResourceProfiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FacilityResourceUsageTypes",
                table: "FacilityResourceUsageTypes");

            migrationBuilder.RenameTable(
                name: "Facilities",
                newName: "facilities");

            migrationBuilder.RenameTable(
                name: "VenueProfiles",
                newName: "venue_profiles");

            migrationBuilder.RenameTable(
                name: "FacilityResourceProfiles",
                newName: "facility_resource_profiles");

            migrationBuilder.RenameTable(
                name: "FacilityResourceUsageTypes",
                newName: "facility_resource_usage_type");

            migrationBuilder.RenameIndex(
                name: "IX_Facilities_venue_profile_id_code",
                table: "facilities",
                newName: "IX_facilities_venue_profile_id_code");

            migrationBuilder.RenameIndex(
                name: "IX_Facilities_tenant_id",
                table: "facilities",
                newName: "IX_facilities_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_tenant_id_code",
                table: "venue_profiles",
                newName: "IX_venue_profiles_tenant_id_code");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_tenant_id",
                table: "venue_profiles",
                newName: "IX_venue_profiles_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_VenueProfiles_site_id",
                table: "venue_profiles",
                newName: "IX_venue_profiles_site_id");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceProfiles_tenant_id",
                table: "facility_resource_profiles",
                newName: "IX_facility_resource_profiles_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceProfiles_facility_id_code",
                table: "facility_resource_profiles",
                newName: "IX_facility_resource_profiles_facility_id_code");

            migrationBuilder.AddPrimaryKey(
                name: "PK_facilities",
                table: "facilities",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_venue_profiles",
                table: "venue_profiles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_facility_resource_profiles",
                table: "facility_resource_profiles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_facility_resource_usage_type",
                table: "facility_resource_usage_type",
                column: "id");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceUsageTypes_facility_resource_profile_id_code",
                table: "facility_resource_usage_type",
                newName: "IX_facility_resource_usage_type_facility_resource_profile_id_c~");

            migrationBuilder.AddForeignKey(
                name: "FK_facilities_venue_profiles_venue_profile_id",
                table: "facilities",
                column: "venue_profile_id",
                principalTable: "venue_profiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_facility_resource_profiles_facilities_facility_id",
                table: "facility_resource_profiles",
                column: "facility_id",
                principalTable: "facilities",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_facility_resource_usage_type_facility_resource_profiles_fac~",
                table: "facility_resource_usage_type",
                column: "facility_resource_profile_id",
                principalTable: "facility_resource_profiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_facilities_venue_profiles_venue_profile_id",
                table: "facilities");

            migrationBuilder.DropForeignKey(
                name: "FK_facility_resource_profiles_facilities_facility_id",
                table: "facility_resource_profiles");

            migrationBuilder.DropForeignKey(
                name: "FK_facility_resource_usage_type_facility_resource_profiles_fac~",
                table: "facility_resource_usage_type");

            migrationBuilder.DropPrimaryKey(
                name: "PK_facilities",
                table: "facilities");

            migrationBuilder.DropPrimaryKey(
                name: "PK_venue_profiles",
                table: "venue_profiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_facility_resource_profiles",
                table: "facility_resource_profiles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_facility_resource_usage_type",
                table: "facility_resource_usage_type");

            migrationBuilder.RenameTable(
                name: "facilities",
                newName: "Facilities");

            migrationBuilder.RenameTable(
                name: "venue_profiles",
                newName: "VenueProfiles");

            migrationBuilder.RenameTable(
                name: "facility_resource_profiles",
                newName: "FacilityResourceProfiles");

            migrationBuilder.RenameTable(
                name: "facility_resource_usage_type",
                newName: "FacilityResourceUsageTypes");

            migrationBuilder.RenameIndex(
                name: "IX_facilities_venue_profile_id_code",
                table: "Facilities",
                newName: "IX_Facilities_venue_profile_id_code");

            migrationBuilder.RenameIndex(
                name: "IX_facilities_tenant_id",
                table: "Facilities",
                newName: "IX_Facilities_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_venue_profiles_tenant_id_code",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_tenant_id_code");

            migrationBuilder.RenameIndex(
                name: "IX_venue_profiles_tenant_id",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_venue_profiles_site_id",
                table: "VenueProfiles",
                newName: "IX_VenueProfiles_site_id");

            migrationBuilder.RenameIndex(
                name: "IX_facility_resource_profiles_tenant_id",
                table: "FacilityResourceProfiles",
                newName: "IX_FacilityResourceProfiles_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_facility_resource_profiles_facility_id_code",
                table: "FacilityResourceProfiles",
                newName: "IX_FacilityResourceProfiles_facility_id_code");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Facilities",
                table: "Facilities",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_VenueProfiles",
                table: "VenueProfiles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FacilityResourceProfiles",
                table: "FacilityResourceProfiles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FacilityResourceUsageTypes",
                table: "FacilityResourceUsageTypes",
                column: "id");

            migrationBuilder.RenameIndex(
                name: "IX_facility_resource_usage_type_facility_resource_profile_id_c~",
                table: "FacilityResourceUsageTypes",
                newName: "IX_FacilityResourceUsageTypes_facility_resource_profile_id_code");

            migrationBuilder.AddForeignKey(
                name: "FK_Facilities_VenueProfiles_venue_profile_id",
                table: "Facilities",
                column: "venue_profile_id",
                principalTable: "VenueProfiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FacilityResourceProfiles_Facilities_facility_id",
                table: "FacilityResourceProfiles",
                column: "facility_id",
                principalTable: "Facilities",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_FacilityResourceUsageTypes_FacilityResourceProfiles_facilit~",
                table: "FacilityResourceUsageTypes",
                column: "facility_resource_profile_id",
                principalTable: "FacilityResourceProfiles",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
