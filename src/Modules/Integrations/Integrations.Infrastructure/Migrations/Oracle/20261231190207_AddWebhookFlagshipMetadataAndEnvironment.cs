using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddWebhookFlagshipMetadataAndEnvironment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ENVIRONMENT",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ICON_COLOR",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "VARCHAR2(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ICON_KEY",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NAME",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OWNER_USER_ID",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "USE_CASE",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WEBHOOK_SUBSCRIPTIONS_TENANT_ID_OWNER_USER_ID",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS",
                columns: new[] { "TENANT_ID", "OWNER_USER_ID" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WEBHOOK_SUBSCRIPTIONS_TENANT_ID_OWNER_USER_ID",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "ENVIRONMENT",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "ICON_COLOR",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "ICON_KEY",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "NAME",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "OWNER_USER_ID",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");

            migrationBuilder.DropColumn(
                name: "USE_CASE",
                schema: "INTEGRATIONS",
                table: "WEBHOOK_SUBSCRIPTIONS");
        }
    }
}
