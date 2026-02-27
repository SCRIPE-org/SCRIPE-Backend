using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddDowngradeTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "downgraded_at",
                table: "TenantSubscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "downgraded_from_edition_id",
                table: "TenantSubscriptions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "downgraded_from_end_date",
                table: "TenantSubscriptions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "downgraded_from_type",
                table: "TenantSubscriptions",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_downgraded_from_edition_id",
                table: "TenantSubscriptions",
                column: "downgraded_from_edition_id");

            migrationBuilder.AddForeignKey(
                name: "FK_TenantSubscriptions_Editions_downgraded_from_edition_id",
                table: "TenantSubscriptions",
                column: "downgraded_from_edition_id",
                principalTable: "Editions",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantSubscriptions_Editions_downgraded_from_edition_id",
                table: "TenantSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_TenantSubscriptions_downgraded_from_edition_id",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "downgraded_at",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "downgraded_from_edition_id",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "downgraded_from_end_date",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "downgraded_from_type",
                table: "TenantSubscriptions");
        }
    }
}
