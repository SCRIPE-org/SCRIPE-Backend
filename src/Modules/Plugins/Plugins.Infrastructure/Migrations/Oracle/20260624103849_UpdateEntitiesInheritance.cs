using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plugins.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the UpdateEntitiesInheritance type.
    /// </summary>
    public partial class UpdateEntitiesInheritance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "MANIFESTJSON",
                table: "PluginVersions",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AddColumn<DateTime>(
                name: "CREATEDAT",
                table: "PluginExecutionLogs",
                type: "TIMESTAMP",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "CREATEDBY",
                table: "PluginExecutionLogs",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MODIFIEDAT",
                table: "PluginExecutionLogs",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "MODIFIEDBY",
                table: "PluginExecutionLogs",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "MANIFESTJSON",
                table: "PluginDefinitions",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");

            migrationBuilder.AlterColumn<string>(
                name: "VALUEJSON",
                table: "PluginDataStores",
                type: "VARCHAR2(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "CLOB");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CREATEDAT",
                table: "PluginExecutionLogs");

            migrationBuilder.DropColumn(
                name: "CREATEDBY",
                table: "PluginExecutionLogs");

            migrationBuilder.DropColumn(
                name: "MODIFIEDAT",
                table: "PluginExecutionLogs");

            migrationBuilder.DropColumn(
                name: "MODIFIEDBY",
                table: "PluginExecutionLogs");

            migrationBuilder.AlterColumn<string>(
                name: "MANIFESTJSON",
                table: "PluginVersions",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(4000)",
                oldMaxLength: 4000);

            migrationBuilder.AlterColumn<string>(
                name: "MANIFESTJSON",
                table: "PluginDefinitions",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(4000)",
                oldMaxLength: 4000);

            migrationBuilder.AlterColumn<string>(
                name: "VALUEJSON",
                table: "PluginDataStores",
                type: "CLOB",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(4000)",
                oldMaxLength: 4000);
        }
    }
}
