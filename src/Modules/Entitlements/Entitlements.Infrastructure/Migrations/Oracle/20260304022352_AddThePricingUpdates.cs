using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddThePricingUpdates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "APPLIEDPROMOCODE",
                table: "TenantSubscriptions",
                type: "VARCHAR2(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "APPLIEDPROMOTIONID",
                table: "TenantSubscriptions",
                type: "RAW(16)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "PROMOTIONDISCOUNT",
                table: "TenantSubscriptions",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "PRICINGSNAPSHOTJSON",
                table: "EditionVersions",
                type: "CLOB",
                maxLength: 8000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "ALLOWLIFETIME",
                table: "Editions",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ALLOWMONTHLY",
                table: "Editions",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ALLOWTRIAL",
                table: "Editions",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "ALLOWYEARLY",
                table: "Editions",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "GRACEPERIODDAYS",
                table: "Editions",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TRIALDISCOUNTPERCENT",
                table: "Editions",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TRIALDURATIONDAYS",
                table: "Editions",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "TRIALISFREE",
                table: "Editions",
                type: "NUMBER(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "EditionPromotions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    DISCOUNTVALUE = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DISCOUNTCURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: true),
                    DURATIONDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    APPLICABLECYCLE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: true),
                    PROMOCODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    REQUIRESCODE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    VALIDFROM = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    VALIDUNTIL = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MAXREDEMPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    CURRENTREDEMPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FIRSTTIMEONLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_EditionPromotions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EditionPromotions_Editions_EDITIONID",
                        column: x => x.EDITIONID,
                        principalTable: "Editions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_EDITIONID",
                table: "EditionPromotions",
                column: "EDITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_EDITIONID_PROMOCODE",
                table: "EditionPromotions",
                columns: new[] { "EDITIONID", "PROMOCODE" },
                unique: true,
                filter: "[PromoCode] IS NOT NULL AND [IsDeleted] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_ISACTIVE",
                table: "EditionPromotions",
                column: "ISACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_ISDELETED",
                table: "EditionPromotions",
                column: "ISDELETED");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "APPLIEDPROMOCODE",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "APPLIEDPROMOTIONID",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "PROMOTIONDISCOUNT",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "PRICINGSNAPSHOTJSON",
                table: "EditionVersions");

            migrationBuilder.DropColumn(
                name: "ALLOWLIFETIME",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "ALLOWMONTHLY",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "ALLOWTRIAL",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "ALLOWYEARLY",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "GRACEPERIODDAYS",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "TRIALDISCOUNTPERCENT",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "TRIALDURATIONDAYS",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "TRIALISFREE",
                table: "Editions");
        }
    }
}
