using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddWebhookFlagshipMetadataAndEnvironment : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Environment",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "IconColor",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IconKey",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Name",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UseCase",
                schema: "integrations",
                table: "WebhookSubscriptions",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_TenantId_OwnerUserId",
                schema: "integrations",
                table: "WebhookSubscriptions",
                columns: new[] { "TenantId", "OwnerUserId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WebhookSubscriptions_TenantId_OwnerUserId",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "Environment",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "IconColor",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "IconKey",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "Name",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                schema: "integrations",
                table: "WebhookSubscriptions");

            migrationBuilder.DropColumn(
                name: "UseCase",
                schema: "integrations",
                table: "WebhookSubscriptions");
        }
    }
}
