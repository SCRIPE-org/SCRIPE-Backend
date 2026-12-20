using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddCatalogPricingScopeAndProvenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "catalogpricing",
                table: "PriceSnapshots",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentId",
                schema: "catalogpricing",
                table: "PriceSnapshots",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "FacilityResourceProfileId",
                schema: "catalogpricing",
                table: "PriceSnapshots",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SiteId",
                schema: "catalogpricing",
                table: "PriceSnapshots",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SourceEntityId",
                schema: "catalogpricing",
                table: "PriceSnapshots",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "SourceEntityTypeKey",
                schema: "catalogpricing",
                table: "PriceSnapshots",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "catalogpricing",
                table: "PriceQuotes",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentId",
                schema: "catalogpricing",
                table: "PriceQuotes",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "FacilityResourceProfileId",
                schema: "catalogpricing",
                table: "PriceQuotes",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SiteId",
                schema: "catalogpricing",
                table: "PriceQuotes",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SourceEntityId",
                schema: "catalogpricing",
                table: "PriceQuotes",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "SourceEntityTypeKey",
                schema: "catalogpricing",
                table: "PriceQuotes",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "BranchId",
                schema: "catalogpricing",
                table: "Offerings",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DepartmentId",
                schema: "catalogpricing",
                table: "Offerings",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SiteId",
                schema: "catalogpricing",
                table: "Offerings",
                type: "uniqueidentifier",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceSnapshots_TenantId_BranchId",
                schema: "catalogpricing",
                table: "PriceSnapshots",
                columns: new[] { "TenantId", "BranchId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceSnapshots_TenantId_SourceEntityTypeKey_SourceEntityId",
                schema: "catalogpricing",
                table: "PriceSnapshots",
                columns: new[] { "TenantId", "SourceEntityTypeKey", "SourceEntityId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuotes_TenantId_BranchId",
                schema: "catalogpricing",
                table: "PriceQuotes",
                columns: new[] { "TenantId", "BranchId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PriceQuotes_TenantId_SourceEntityTypeKey_SourceEntityId",
                schema: "catalogpricing",
                table: "PriceQuotes",
                columns: new[] { "TenantId", "SourceEntityTypeKey", "SourceEntityId" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_Offerings_TenantId_BranchId",
                schema: "catalogpricing",
                table: "Offerings",
                columns: new[] { "TenantId", "BranchId" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PriceSnapshots_TenantId_BranchId",
                schema: "catalogpricing",
                table: "PriceSnapshots"
            );

            migrationBuilder.DropIndex(
                name: "IX_PriceSnapshots_TenantId_SourceEntityTypeKey_SourceEntityId",
                schema: "catalogpricing",
                table: "PriceSnapshots"
            );

            migrationBuilder.DropIndex(
                name: "IX_PriceQuotes_TenantId_BranchId",
                schema: "catalogpricing",
                table: "PriceQuotes"
            );

            migrationBuilder.DropIndex(
                name: "IX_PriceQuotes_TenantId_SourceEntityTypeKey_SourceEntityId",
                schema: "catalogpricing",
                table: "PriceQuotes"
            );

            migrationBuilder.DropIndex(
                name: "IX_Offerings_TenantId_BranchId",
                schema: "catalogpricing",
                table: "Offerings"
            );

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "catalogpricing",
                table: "PriceSnapshots"
            );

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                schema: "catalogpricing",
                table: "PriceSnapshots"
            );

            migrationBuilder.DropColumn(
                name: "FacilityResourceProfileId",
                schema: "catalogpricing",
                table: "PriceSnapshots"
            );

            migrationBuilder.DropColumn(
                name: "SiteId",
                schema: "catalogpricing",
                table: "PriceSnapshots"
            );

            migrationBuilder.DropColumn(
                name: "SourceEntityId",
                schema: "catalogpricing",
                table: "PriceSnapshots"
            );

            migrationBuilder.DropColumn(
                name: "SourceEntityTypeKey",
                schema: "catalogpricing",
                table: "PriceSnapshots"
            );

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "catalogpricing",
                table: "PriceQuotes"
            );

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                schema: "catalogpricing",
                table: "PriceQuotes"
            );

            migrationBuilder.DropColumn(
                name: "FacilityResourceProfileId",
                schema: "catalogpricing",
                table: "PriceQuotes"
            );

            migrationBuilder.DropColumn(
                name: "SiteId",
                schema: "catalogpricing",
                table: "PriceQuotes"
            );

            migrationBuilder.DropColumn(
                name: "SourceEntityId",
                schema: "catalogpricing",
                table: "PriceQuotes"
            );

            migrationBuilder.DropColumn(
                name: "SourceEntityTypeKey",
                schema: "catalogpricing",
                table: "PriceQuotes"
            );

            migrationBuilder.DropColumn(
                name: "BranchId",
                schema: "catalogpricing",
                table: "Offerings"
            );

            migrationBuilder.DropColumn(
                name: "DepartmentId",
                schema: "catalogpricing",
                table: "Offerings"
            );

            migrationBuilder.DropColumn(
                name: "SiteId",
                schema: "catalogpricing",
                table: "Offerings"
            );
        }
    }
}
