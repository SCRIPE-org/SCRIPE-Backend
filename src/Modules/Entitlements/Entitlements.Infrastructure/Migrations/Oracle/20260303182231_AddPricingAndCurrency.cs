using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddPricingAndCurrency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ADJUSTMENTAMOUNT",
                table: "TenantSubscriptions",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "BASEAMOUNT",
                table: "TenantSubscriptions",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "CURRENCY",
                table: "TenantSubscriptions",
                type: "NVARCHAR2(10)",
                maxLength: 10,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "EXCHANGERATETOUSD",
                table: "TenantSubscriptions",
                type: "decimal(18,6)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TOTALAMOUNT",
                table: "TenantSubscriptions",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TOTALAMOUNTUSD",
                table: "TenantSubscriptions",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "EditionPrices",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    BILLINGCYCLE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    AMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EditionPrices", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EditionPrices_Editions_EDITIONID",
                        column: x => x.EDITIONID,
                        principalTable: "Editions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "OverrideCostAdjustments",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OVERRIDEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AMOUNTUSD = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OverrideCostAdjustments", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OverrideCostAdjustments_TenantFeatureOverrides_OVERRIDEID",
                        column: x => x.OVERRIDEID,
                        principalTable: "TenantFeatureOverrides",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EditionPrices_EDITIONID",
                table: "EditionPrices",
                column: "EDITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPrices_EDITIONID_CURRENCY_BILLINGCYCLE",
                table: "EditionPrices",
                columns: new[] { "EDITIONID", "CURRENCY", "BILLINGCYCLE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionPrices_ISDELETED",
                table: "EditionPrices",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_ISDELETED",
                table: "OverrideCostAdjustments",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_OVERRIDEID",
                table: "OverrideCostAdjustments",
                column: "OVERRIDEID",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EditionPrices");

            migrationBuilder.DropTable(
                name: "OverrideCostAdjustments");

            migrationBuilder.DropColumn(
                name: "ADJUSTMENTAMOUNT",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "BASEAMOUNT",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "CURRENCY",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "EXCHANGERATETOUSD",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "TOTALAMOUNT",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "TOTALAMOUNTUSD",
                table: "TenantSubscriptions");
        }
    }
}
