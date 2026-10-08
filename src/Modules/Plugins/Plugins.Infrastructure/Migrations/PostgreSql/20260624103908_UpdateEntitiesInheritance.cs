using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Plugins.Infrastructure.Migrations.PostgreSql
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
                name: "manifest_json",
                table: "PluginVersions",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<DateTime>(
                name: "created_at",
                table: "PluginExecutionLogs",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<Guid>(
                name: "created_by",
                table: "PluginExecutionLogs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "modified_at",
                table: "PluginExecutionLogs",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "modified_by",
                table: "PluginExecutionLogs",
                type: "uuid",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "manifest_json",
                table: "PluginDefinitions",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "value_json",
                table: "PluginDataStores",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "created_at",
                table: "PluginExecutionLogs");

            migrationBuilder.DropColumn(
                name: "created_by",
                table: "PluginExecutionLogs");

            migrationBuilder.DropColumn(
                name: "modified_at",
                table: "PluginExecutionLogs");

            migrationBuilder.DropColumn(
                name: "modified_by",
                table: "PluginExecutionLogs");

            migrationBuilder.AlterColumn<string>(
                name: "manifest_json",
                table: "PluginVersions",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000);

            migrationBuilder.AlterColumn<string>(
                name: "manifest_json",
                table: "PluginDefinitions",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000);

            migrationBuilder.AlterColumn<string>(
                name: "value_json",
                table: "PluginDataStores",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(4000)",
                oldMaxLength: 4000);
        }
    }
}
