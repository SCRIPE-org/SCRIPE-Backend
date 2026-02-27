using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class FallbackEdition : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "expiry_behavior",
                table: "TenantSubscriptions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "fallback_edition_id",
                table: "Editions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Editions_fallback_edition_id",
                table: "Editions",
                column: "fallback_edition_id");

            migrationBuilder.AddForeignKey(
                name: "FK_Editions_Editions_fallback_edition_id",
                table: "Editions",
                column: "fallback_edition_id",
                principalTable: "Editions",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Editions_Editions_fallback_edition_id",
                table: "Editions");

            migrationBuilder.DropIndex(
                name: "IX_Editions_fallback_edition_id",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "expiry_behavior",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "fallback_edition_id",
                table: "Editions");
        }
    }
}
