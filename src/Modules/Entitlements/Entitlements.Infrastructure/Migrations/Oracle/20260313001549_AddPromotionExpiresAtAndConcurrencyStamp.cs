using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddPromotionExpiresAtAndConcurrencyStamp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CONCURRENCYSTAMP",
                table: "TenantSubscriptions",
                type: "RAW(16)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTime>(
                name: "PROMOTIONEXPIRESAT",
                table: "TenantSubscriptions",
                type: "TIMESTAMP",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CONCURRENCYSTAMP",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "PROMOTIONEXPIRESAT",
                table: "TenantSubscriptions");
        }
    }
}
