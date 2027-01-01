using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddApiKeyFlagshipMetadataAndSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "allowed_origins",
                schema: "integrations",
                table: "api_keys",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "environment",
                schema: "integrations",
                table: "api_keys",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "icon_color",
                schema: "integrations",
                table: "api_keys",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "icon_key",
                schema: "integrations",
                table: "api_keys",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "notify_on_expiry",
                schema: "integrations",
                table: "api_keys",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "notify_on_unusual_activity",
                schema: "integrations",
                table: "api_keys",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "owner_user_id",
                schema: "integrations",
                table: "api_keys",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "use_case",
                schema: "integrations",
                table: "api_keys",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_api_keys_tenant_id_owner_user_id",
                schema: "integrations",
                table: "api_keys",
                columns: new[] { "tenant_id", "owner_user_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_api_keys_tenant_id_owner_user_id",
                schema: "integrations",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "allowed_origins",
                schema: "integrations",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "environment",
                schema: "integrations",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "icon_color",
                schema: "integrations",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "icon_key",
                schema: "integrations",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "notify_on_expiry",
                schema: "integrations",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "notify_on_unusual_activity",
                schema: "integrations",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "owner_user_id",
                schema: "integrations",
                table: "api_keys");

            migrationBuilder.DropColumn(
                name: "use_case",
                schema: "integrations",
                table: "api_keys");
        }
    }
}
