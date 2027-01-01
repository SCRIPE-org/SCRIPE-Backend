using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddApiKeyFlagshipMetadataAndSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ALLOWED_ORIGINS",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                type: "VARCHAR2(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ENVIRONMENT",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ICON_COLOR",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                type: "VARCHAR2(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ICON_KEY",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "NOTIFY_ON_EXPIRY",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "NOTIFY_ON_UNUSUAL_ACTIVITY",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "OWNER_USER_ID",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "USE_CASE",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_API_KEYS_TENANT_ID_OWNER_USER_ID",
                schema: "INTEGRATIONS",
                table: "API_KEYS",
                columns: new[] { "TENANT_ID", "OWNER_USER_ID" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_API_KEYS_TENANT_ID_OWNER_USER_ID",
                schema: "INTEGRATIONS",
                table: "API_KEYS");

            migrationBuilder.DropColumn(
                name: "ALLOWED_ORIGINS",
                schema: "INTEGRATIONS",
                table: "API_KEYS");

            migrationBuilder.DropColumn(
                name: "ENVIRONMENT",
                schema: "INTEGRATIONS",
                table: "API_KEYS");

            migrationBuilder.DropColumn(
                name: "ICON_COLOR",
                schema: "INTEGRATIONS",
                table: "API_KEYS");

            migrationBuilder.DropColumn(
                name: "ICON_KEY",
                schema: "INTEGRATIONS",
                table: "API_KEYS");

            migrationBuilder.DropColumn(
                name: "NOTIFY_ON_EXPIRY",
                schema: "INTEGRATIONS",
                table: "API_KEYS");

            migrationBuilder.DropColumn(
                name: "NOTIFY_ON_UNUSUAL_ACTIVITY",
                schema: "INTEGRATIONS",
                table: "API_KEYS");

            migrationBuilder.DropColumn(
                name: "OWNER_USER_ID",
                schema: "INTEGRATIONS",
                table: "API_KEYS");

            migrationBuilder.DropColumn(
                name: "USE_CASE",
                schema: "INTEGRATIONS",
                table: "API_KEYS");
        }
    }
}
