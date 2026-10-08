using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Marketplace.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddMarketplaceCommissionSystem type.
    /// </summary>
    public partial class AddMarketplaceCommissionSystem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "COMMISSION_RATE_OVERRIDE",
                table: "DEVELOPER_PROFILES",
                type: "DECIMAL(5,4)",
                precision: 5,
                scale: 4,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "COMMISSION_AMOUNT",
                table: "DEVELOPER_PAYOUTS",
                type: "DECIMAL(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "COMMISSION_RATE",
                table: "DEVELOPER_PAYOUTS",
                type: "DECIMAL(5,4)",
                precision: 5,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "GROSS_AMOUNT",
                table: "DEVELOPER_PAYOUTS",
                type: "DECIMAL(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "MARKETPLACE_COMMISSION_SETTINGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GLOBAL_COMMISSION_RATE = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MARKETPLACE_COMMISSION_SETTINGS", x => x.ID);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MARKETPLACE_COMMISSION_SETTINGS");

            migrationBuilder.DropColumn(
                name: "COMMISSION_RATE_OVERRIDE",
                table: "DEVELOPER_PROFILES");

            migrationBuilder.DropColumn(
                name: "COMMISSION_AMOUNT",
                table: "DEVELOPER_PAYOUTS");

            migrationBuilder.DropColumn(
                name: "COMMISSION_RATE",
                table: "DEVELOPER_PAYOUTS");

            migrationBuilder.DropColumn(
                name: "GROSS_AMOUNT",
                table: "DEVELOPER_PAYOUTS");
        }
    }
}
