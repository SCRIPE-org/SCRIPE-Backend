using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddRegulationConsentVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DataInventoryItems_MODULENAME_ENTITYNAME_FIELDNAME",
                table: "DataInventoryItems");

            migrationBuilder.AddColumn<string>(
                name: "CURRENTCONSENTVERSION",
                table: "RegulationProfiles",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "LEGALBASIS",
                table: "DataInventoryItems",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "FIELDNAME",
                table: "DataInventoryItems",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "ENTITYNAME",
                table: "DataInventoryItems",
                type: "VARCHAR2(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<string>(
                name: "NOTE",
                table: "DataInventoryItems",
                type: "VARCHAR2(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TENANTID",
                table: "DataInventoryItems",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_DataInventoryItems_TENANTID",
                table: "DataInventoryItems",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_DataInventoryItems_TENANTID_MODULENAME_ENTITYNAME_FIELDNAME",
                table: "DataInventoryItems",
                columns: new[] { "TENANTID", "MODULENAME", "ENTITYNAME", "FIELDNAME" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DataInventoryItems_TENANTID",
                table: "DataInventoryItems");

            migrationBuilder.DropIndex(
                name: "IX_DataInventoryItems_TENANTID_MODULENAME_ENTITYNAME_FIELDNAME",
                table: "DataInventoryItems");

            migrationBuilder.DropColumn(
                name: "CURRENTCONSENTVERSION",
                table: "RegulationProfiles");

            migrationBuilder.DropColumn(
                name: "NOTE",
                table: "DataInventoryItems");

            migrationBuilder.DropColumn(
                name: "TENANTID",
                table: "DataInventoryItems");

            migrationBuilder.AlterColumn<string>(
                name: "LEGALBASIS",
                table: "DataInventoryItems",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "FIELDNAME",
                table: "DataInventoryItems",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "ENTITYNAME",
                table: "DataInventoryItems",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(200)",
                oldMaxLength: 200);

            migrationBuilder.CreateIndex(
                name: "IX_DataInventoryItems_MODULENAME_ENTITYNAME_FIELDNAME",
                table: "DataInventoryItems",
                columns: new[] { "MODULENAME", "ENTITYNAME", "FIELDNAME" },
                unique: true);
        }
    }
}
