using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddRegulationConsentVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DataInventoryItems_module_name_entity_name_field_name",
                table: "DataInventoryItems");

            migrationBuilder.AddColumn<string>(
                name: "current_consent_version",
                table: "RegulationProfiles",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "legal_basis",
                table: "DataInventoryItems",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "field_name",
                table: "DataInventoryItems",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "entity_name",
                table: "DataInventoryItems",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<string>(
                name: "note",
                table: "DataInventoryItems",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "tenant_id",
                table: "DataInventoryItems",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_DataInventoryItems_tenant_id",
                table: "DataInventoryItems",
                column: "tenant_id");

            migrationBuilder.CreateIndex(
                name: "IX_DataInventoryItems_tenant_id_module_name_entity_name_field_~",
                table: "DataInventoryItems",
                columns: new[] { "tenant_id", "module_name", "entity_name", "field_name" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DataInventoryItems_tenant_id",
                table: "DataInventoryItems");

            migrationBuilder.DropIndex(
                name: "IX_DataInventoryItems_tenant_id_module_name_entity_name_field_~",
                table: "DataInventoryItems");

            migrationBuilder.DropColumn(
                name: "current_consent_version",
                table: "RegulationProfiles");

            migrationBuilder.DropColumn(
                name: "note",
                table: "DataInventoryItems");

            migrationBuilder.DropColumn(
                name: "tenant_id",
                table: "DataInventoryItems");

            migrationBuilder.AlterColumn<string>(
                name: "legal_basis",
                table: "DataInventoryItems",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "field_name",
                table: "DataInventoryItems",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "entity_name",
                table: "DataInventoryItems",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.CreateIndex(
                name: "IX_DataInventoryItems_module_name_entity_name_field_name",
                table: "DataInventoryItems",
                columns: new[] { "module_name", "entity_name", "field_name" },
                unique: true);
        }
    }
}
