using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddDowngradeTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DowngradedAt",
                table: "TenantSubscriptions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DowngradedFromEditionId",
                table: "TenantSubscriptions",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DowngradedFromEndDate",
                table: "TenantSubscriptions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DowngradedFromType",
                table: "TenantSubscriptions",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_DowngradedFromEditionId",
                table: "TenantSubscriptions",
                column: "DowngradedFromEditionId");

            migrationBuilder.AddForeignKey(
                name: "FK_TenantSubscriptions_Editions_DowngradedFromEditionId",
                table: "TenantSubscriptions",
                column: "DowngradedFromEditionId",
                principalTable: "Editions",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantSubscriptions_Editions_DowngradedFromEditionId",
                table: "TenantSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_TenantSubscriptions_DowngradedFromEditionId",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "DowngradedAt",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "DowngradedFromEditionId",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "DowngradedFromEndDate",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "DowngradedFromType",
                table: "TenantSubscriptions");
        }
    }
}
