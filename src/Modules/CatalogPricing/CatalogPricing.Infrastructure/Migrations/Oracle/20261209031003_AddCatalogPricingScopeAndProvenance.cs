using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddCatalogPricingScopeAndProvenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "BRANCH_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DEPARTMENT_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "FACILITY_RESOURCE_PROFILE_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SITE_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SOURCE_ENTITY_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "SOURCE_ENTITY_TYPE_KEY",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS",
                type: "VARCHAR2(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "BRANCH_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DEPARTMENT_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "FACILITY_RESOURCE_PROFILE_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SITE_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SOURCE_ENTITY_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "SOURCE_ENTITY_TYPE_KEY",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                type: "VARCHAR2(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "BRANCH_ID",
                schema: "CATALOGPRICING",
                table: "OFFERINGS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DEPARTMENT_ID",
                schema: "CATALOGPRICING",
                table: "OFFERINGS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "SITE_ID",
                schema: "CATALOGPRICING",
                table: "OFFERINGS",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOTS_TENANT_ID_BRANCH_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS",
                columns: new[] { "TENANT_ID", "BRANCH_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOTS_TENANT_ID_SOURCE_ENTITY_TYPE_KEY_SOURCE_ENTITY_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS",
                columns: new[] { "TENANT_ID", "SOURCE_ENTITY_TYPE_KEY", "SOURCE_ENTITY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_BRANCH_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                columns: new[] { "TENANT_ID", "BRANCH_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_SOURCE_ENTITY_TYPE_KEY_SOURCE_ENTITY_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                columns: new[] { "TENANT_ID", "SOURCE_ENTITY_TYPE_KEY", "SOURCE_ENTITY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OFFERINGS_TENANT_ID_BRANCH_ID",
                schema: "CATALOGPRICING",
                table: "OFFERINGS",
                columns: new[] { "TENANT_ID", "BRANCH_ID" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PRICE_SNAPSHOTS_TENANT_ID_BRANCH_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS"
            );

            migrationBuilder.DropIndex(
                name: "IX_PRICE_SNAPSHOTS_TENANT_ID_SOURCE_ENTITY_TYPE_KEY_SOURCE_ENTITY_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS"
            );

            migrationBuilder.DropIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_BRANCH_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES"
            );

            migrationBuilder.DropIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_SOURCE_ENTITY_TYPE_KEY_SOURCE_ENTITY_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES"
            );

            migrationBuilder.DropIndex(
                name: "IX_OFFERINGS_TENANT_ID_BRANCH_ID",
                schema: "CATALOGPRICING",
                table: "OFFERINGS"
            );

            migrationBuilder.DropColumn(
                name: "BRANCH_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS"
            );

            migrationBuilder.DropColumn(
                name: "DEPARTMENT_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS"
            );

            migrationBuilder.DropColumn(
                name: "FACILITY_RESOURCE_PROFILE_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS"
            );

            migrationBuilder.DropColumn(
                name: "SITE_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS"
            );

            migrationBuilder.DropColumn(
                name: "SOURCE_ENTITY_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS"
            );

            migrationBuilder.DropColumn(
                name: "SOURCE_ENTITY_TYPE_KEY",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS"
            );

            migrationBuilder.DropColumn(
                name: "BRANCH_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES"
            );

            migrationBuilder.DropColumn(
                name: "DEPARTMENT_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES"
            );

            migrationBuilder.DropColumn(
                name: "FACILITY_RESOURCE_PROFILE_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES"
            );

            migrationBuilder.DropColumn(
                name: "SITE_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES"
            );

            migrationBuilder.DropColumn(
                name: "SOURCE_ENTITY_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES"
            );

            migrationBuilder.DropColumn(
                name: "SOURCE_ENTITY_TYPE_KEY",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES"
            );

            migrationBuilder.DropColumn(
                name: "BRANCH_ID",
                schema: "CATALOGPRICING",
                table: "OFFERINGS"
            );

            migrationBuilder.DropColumn(
                name: "DEPARTMENT_ID",
                schema: "CATALOGPRICING",
                table: "OFFERINGS"
            );

            migrationBuilder.DropColumn(
                name: "SITE_ID",
                schema: "CATALOGPRICING",
                table: "OFFERINGS"
            );
        }
    }
}
