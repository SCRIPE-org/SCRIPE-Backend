using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddWebhookFlagshipMetadataAndEnvironment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "environment",
                schema: "integrations",
                table: "webhook_subscriptions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "icon_color",
                schema: "integrations",
                table: "webhook_subscriptions",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "icon_key",
                schema: "integrations",
                table: "webhook_subscriptions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "name",
                schema: "integrations",
                table: "webhook_subscriptions",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "owner_user_id",
                schema: "integrations",
                table: "webhook_subscriptions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "use_case",
                schema: "integrations",
                table: "webhook_subscriptions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_webhook_subscriptions_tenant_id_owner_user_id",
                schema: "integrations",
                table: "webhook_subscriptions",
                columns: new[] { "tenant_id", "owner_user_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_webhook_subscriptions_tenant_id_owner_user_id",
                schema: "integrations",
                table: "webhook_subscriptions");

            migrationBuilder.DropColumn(
                name: "environment",
                schema: "integrations",
                table: "webhook_subscriptions");

            migrationBuilder.DropColumn(
                name: "icon_color",
                schema: "integrations",
                table: "webhook_subscriptions");

            migrationBuilder.DropColumn(
                name: "icon_key",
                schema: "integrations",
                table: "webhook_subscriptions");

            migrationBuilder.DropColumn(
                name: "name",
                schema: "integrations",
                table: "webhook_subscriptions");

            migrationBuilder.DropColumn(
                name: "owner_user_id",
                schema: "integrations",
                table: "webhook_subscriptions");

            migrationBuilder.DropColumn(
                name: "use_case",
                schema: "integrations",
                table: "webhook_subscriptions");
        }
    }
}
