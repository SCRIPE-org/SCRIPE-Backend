using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddDowngradeTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "DOWNGRADEDAT",
                table: "TenantSubscriptions",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DOWNGRADEDFROMEDITIONID",
                table: "TenantSubscriptions",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DOWNGRADEDFROMENDDATE",
                table: "TenantSubscriptions",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DOWNGRADEDFROMTYPE",
                table: "TenantSubscriptions",
                type: "NVARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_DOWNGRADEDFROMEDITIONID",
                table: "TenantSubscriptions",
                column: "DOWNGRADEDFROMEDITIONID");

            migrationBuilder.AddForeignKey(
                name: "FK_TenantSubscriptions_Editions_DOWNGRADEDFROMEDITIONID",
                table: "TenantSubscriptions",
                column: "DOWNGRADEDFROMEDITIONID",
                principalTable: "Editions",
                principalColumn: "ID",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TenantSubscriptions_Editions_DOWNGRADEDFROMEDITIONID",
                table: "TenantSubscriptions");

            migrationBuilder.DropIndex(
                name: "IX_TenantSubscriptions_DOWNGRADEDFROMEDITIONID",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "DOWNGRADEDAT",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "DOWNGRADEDFROMEDITIONID",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "DOWNGRADEDFROMENDDATE",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "DOWNGRADEDFROMTYPE",
                table: "TenantSubscriptions");
        }
    }
}
