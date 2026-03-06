using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddRefundTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "REFUNDAMOUNT",
                table: "TenantSubscriptions",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<DateTime>(
                name: "REFUNDEDAT",
                table: "TenantSubscriptions",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "REFUNDREASON",
                table: "TenantSubscriptions",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "REFUNDTYPE",
                table: "TenantSubscriptions",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "REFUNDAMOUNT",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "REFUNDEDAT",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "REFUNDREASON",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "REFUNDTYPE",
                table: "TenantSubscriptions");
        }
    }
}
