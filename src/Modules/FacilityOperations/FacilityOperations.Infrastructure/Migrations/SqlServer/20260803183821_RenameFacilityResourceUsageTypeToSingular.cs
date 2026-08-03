using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FacilityOperations.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class RenameFacilityResourceUsageTypeToSingular : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FacilityResourceUsageTypes_FacilityResourceProfiles_FacilityResourceProfileId",
                table: "FacilityResourceUsageTypes");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FacilityResourceUsageTypes",
                table: "FacilityResourceUsageTypes");

            migrationBuilder.RenameTable(
                name: "FacilityResourceUsageTypes",
                newName: "FacilityResourceUsageType");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceUsageTypes_FacilityResourceProfileId_Code",
                table: "FacilityResourceUsageType",
                newName: "IX_FacilityResourceUsageType_FacilityResourceProfileId_Code");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FacilityResourceUsageType",
                table: "FacilityResourceUsageType",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_FacilityResourceUsageType_FacilityResourceProfiles_FacilityResourceProfileId",
                table: "FacilityResourceUsageType",
                column: "FacilityResourceProfileId",
                principalTable: "FacilityResourceProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_FacilityResourceUsageType_FacilityResourceProfiles_FacilityResourceProfileId",
                table: "FacilityResourceUsageType");

            migrationBuilder.DropPrimaryKey(
                name: "PK_FacilityResourceUsageType",
                table: "FacilityResourceUsageType");

            migrationBuilder.RenameTable(
                name: "FacilityResourceUsageType",
                newName: "FacilityResourceUsageTypes");

            migrationBuilder.RenameIndex(
                name: "IX_FacilityResourceUsageType_FacilityResourceProfileId_Code",
                table: "FacilityResourceUsageTypes",
                newName: "IX_FacilityResourceUsageTypes_FacilityResourceProfileId_Code");

            migrationBuilder.AddPrimaryKey(
                name: "PK_FacilityResourceUsageTypes",
                table: "FacilityResourceUsageTypes",
                column: "Id");

            migrationBuilder.AddForeignKey(
                name: "FK_FacilityResourceUsageTypes_FacilityResourceProfiles_FacilityResourceProfileId",
                table: "FacilityResourceUsageTypes",
                column: "FacilityResourceProfileId",
                principalTable: "FacilityResourceProfiles",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
