using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddRegulationConsentVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DataInventoryItems_ModuleName_EntityName_FieldName",
                table: "DataInventoryItems");

            migrationBuilder.AddColumn<string>(
                name: "CurrentConsentVersion",
                table: "RegulationProfiles",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "LegalBasis",
                table: "DataInventoryItems",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(50)",
                oldMaxLength: 50);

            migrationBuilder.AlterColumn<string>(
                name: "FieldName",
                table: "DataInventoryItems",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "EntityName",
                table: "DataInventoryItems",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<string>(
                name: "Note",
                table: "DataInventoryItems",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "TenantId",
                table: "DataInventoryItems",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_DataInventoryItems_TenantId",
                table: "DataInventoryItems",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_DataInventoryItems_TenantId_ModuleName_EntityName_FieldName",
                table: "DataInventoryItems",
                columns: new[] { "TenantId", "ModuleName", "EntityName", "FieldName" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DataInventoryItems_TenantId",
                table: "DataInventoryItems");

            migrationBuilder.DropIndex(
                name: "IX_DataInventoryItems_TenantId_ModuleName_EntityName_FieldName",
                table: "DataInventoryItems");

            migrationBuilder.DropColumn(
                name: "CurrentConsentVersion",
                table: "RegulationProfiles");

            migrationBuilder.DropColumn(
                name: "Note",
                table: "DataInventoryItems");

            migrationBuilder.DropColumn(
                name: "TenantId",
                table: "DataInventoryItems");

            migrationBuilder.AlterColumn<string>(
                name: "LegalBasis",
                table: "DataInventoryItems",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AlterColumn<string>(
                name: "FieldName",
                table: "DataInventoryItems",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "EntityName",
                table: "DataInventoryItems",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200);

            migrationBuilder.CreateIndex(
                name: "IX_DataInventoryItems_ModuleName_EntityName_FieldName",
                table: "DataInventoryItems",
                columns: new[] { "ModuleName", "EntityName", "FieldName" },
                unique: true);
        }
    }
}
