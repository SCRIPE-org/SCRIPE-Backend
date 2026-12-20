using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddCatalogPricingScopeAndProvenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                schema: "catalogpricing",
                table: "price_snapshots",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "department_id",
                schema: "catalogpricing",
                table: "price_snapshots",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "facility_resource_profile_id",
                schema: "catalogpricing",
                table: "price_snapshots",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "site_id",
                schema: "catalogpricing",
                table: "price_snapshots",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "source_entity_id",
                schema: "catalogpricing",
                table: "price_snapshots",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "source_entity_type_key",
                schema: "catalogpricing",
                table: "price_snapshots",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                schema: "catalogpricing",
                table: "price_quotes",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "department_id",
                schema: "catalogpricing",
                table: "price_quotes",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "facility_resource_profile_id",
                schema: "catalogpricing",
                table: "price_quotes",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "site_id",
                schema: "catalogpricing",
                table: "price_quotes",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "source_entity_id",
                schema: "catalogpricing",
                table: "price_quotes",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "source_entity_type_key",
                schema: "catalogpricing",
                table: "price_quotes",
                type: "character varying(128)",
                maxLength: 128,
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "branch_id",
                schema: "catalogpricing",
                table: "offerings",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "department_id",
                schema: "catalogpricing",
                table: "offerings",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "site_id",
                schema: "catalogpricing",
                table: "offerings",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_snapshots_tenant_id_branch_id",
                schema: "catalogpricing",
                table: "price_snapshots",
                columns: new[] { "tenant_id", "branch_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_snapshots_tenant_id_source_entity_type_key_source_ent~",
                schema: "catalogpricing",
                table: "price_snapshots",
                columns: new[] { "tenant_id", "source_entity_type_key", "source_entity_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quotes_tenant_id_branch_id",
                schema: "catalogpricing",
                table: "price_quotes",
                columns: new[] { "tenant_id", "branch_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quotes_tenant_id_source_entity_type_key_source_entity~",
                schema: "catalogpricing",
                table: "price_quotes",
                columns: new[] { "tenant_id", "source_entity_type_key", "source_entity_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_offerings_tenant_id_branch_id",
                schema: "catalogpricing",
                table: "offerings",
                columns: new[] { "tenant_id", "branch_id" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_price_snapshots_tenant_id_branch_id",
                schema: "catalogpricing",
                table: "price_snapshots"
            );

            migrationBuilder.DropIndex(
                name: "IX_price_snapshots_tenant_id_source_entity_type_key_source_ent~",
                schema: "catalogpricing",
                table: "price_snapshots"
            );

            migrationBuilder.DropIndex(
                name: "IX_price_quotes_tenant_id_branch_id",
                schema: "catalogpricing",
                table: "price_quotes"
            );

            migrationBuilder.DropIndex(
                name: "IX_price_quotes_tenant_id_source_entity_type_key_source_entity~",
                schema: "catalogpricing",
                table: "price_quotes"
            );

            migrationBuilder.DropIndex(
                name: "IX_offerings_tenant_id_branch_id",
                schema: "catalogpricing",
                table: "offerings"
            );

            migrationBuilder.DropColumn(
                name: "branch_id",
                schema: "catalogpricing",
                table: "price_snapshots"
            );

            migrationBuilder.DropColumn(
                name: "department_id",
                schema: "catalogpricing",
                table: "price_snapshots"
            );

            migrationBuilder.DropColumn(
                name: "facility_resource_profile_id",
                schema: "catalogpricing",
                table: "price_snapshots"
            );

            migrationBuilder.DropColumn(
                name: "site_id",
                schema: "catalogpricing",
                table: "price_snapshots"
            );

            migrationBuilder.DropColumn(
                name: "source_entity_id",
                schema: "catalogpricing",
                table: "price_snapshots"
            );

            migrationBuilder.DropColumn(
                name: "source_entity_type_key",
                schema: "catalogpricing",
                table: "price_snapshots"
            );

            migrationBuilder.DropColumn(
                name: "branch_id",
                schema: "catalogpricing",
                table: "price_quotes"
            );

            migrationBuilder.DropColumn(
                name: "department_id",
                schema: "catalogpricing",
                table: "price_quotes"
            );

            migrationBuilder.DropColumn(
                name: "facility_resource_profile_id",
                schema: "catalogpricing",
                table: "price_quotes"
            );

            migrationBuilder.DropColumn(
                name: "site_id",
                schema: "catalogpricing",
                table: "price_quotes"
            );

            migrationBuilder.DropColumn(
                name: "source_entity_id",
                schema: "catalogpricing",
                table: "price_quotes"
            );

            migrationBuilder.DropColumn(
                name: "source_entity_type_key",
                schema: "catalogpricing",
                table: "price_quotes"
            );

            migrationBuilder.DropColumn(
                name: "branch_id",
                schema: "catalogpricing",
                table: "offerings"
            );

            migrationBuilder.DropColumn(
                name: "department_id",
                schema: "catalogpricing",
                table: "offerings"
            );

            migrationBuilder.DropColumn(
                name: "site_id",
                schema: "catalogpricing",
                table: "offerings"
            );
        }
    }
}
