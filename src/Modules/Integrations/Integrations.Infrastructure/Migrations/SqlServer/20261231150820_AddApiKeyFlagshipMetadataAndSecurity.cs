using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Integrations.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddApiKeyFlagshipMetadataAndSecurity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AllowedOrigins",
                schema: "integrations",
                table: "ApiKeys",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Environment",
                schema: "integrations",
                table: "ApiKeys",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "IconColor",
                schema: "integrations",
                table: "ApiKeys",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "IconKey",
                schema: "integrations",
                table: "ApiKeys",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "NotifyOnExpiry",
                schema: "integrations",
                table: "ApiKeys",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "NotifyOnUnusualActivity",
                schema: "integrations",
                table: "ApiKeys",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "OwnerUserId",
                schema: "integrations",
                table: "ApiKeys",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UseCase",
                schema: "integrations",
                table: "ApiKeys",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApiKeys_TenantId_OwnerUserId",
                schema: "integrations",
                table: "ApiKeys",
                columns: new[] { "TenantId", "OwnerUserId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ApiKeys_TenantId_OwnerUserId",
                schema: "integrations",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "AllowedOrigins",
                schema: "integrations",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "Environment",
                schema: "integrations",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "IconColor",
                schema: "integrations",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "IconKey",
                schema: "integrations",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "NotifyOnExpiry",
                schema: "integrations",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "NotifyOnUnusualActivity",
                schema: "integrations",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "OwnerUserId",
                schema: "integrations",
                table: "ApiKeys");

            migrationBuilder.DropColumn(
                name: "UseCase",
                schema: "integrations",
                table: "ApiKeys");
        }
    }
}
