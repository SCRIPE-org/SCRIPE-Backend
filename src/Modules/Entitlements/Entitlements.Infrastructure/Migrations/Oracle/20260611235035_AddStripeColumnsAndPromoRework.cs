using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddStripeColumnsAndPromoRework type.
    /// </summary>
    public partial class AddStripeColumnsAndPromoRework : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "STRIPEPRODUCTID",
                table: "Editions",
                type: "VARCHAR2(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DURATIONMONTHS",
                table: "EditionPromotions",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DURATIONTYPE",
                table: "EditionPromotions",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "LASTSYNCEDAT",
                table: "EditionPromotions",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "STRIPECOUPONID",
                table: "EditionPromotions",
                type: "VARCHAR2(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "STRIPEPROMOTIONCODEID",
                table: "EditionPromotions",
                type: "VARCHAR2(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SYNCERROR",
                table: "EditionPromotions",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SYNCSTATUS",
                table: "EditionPromotions",
                type: "NVARCHAR2(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "STRIPEPRICEID",
                table: "EditionPrices",
                type: "VARCHAR2(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OperationalAlerts",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    SEVERITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TITLE = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: false),
                    DETAIL = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    RECOMMENDEDACTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    PAYLOADJSON = table.Column<string>(type: "CLOB", nullable: true),
                    STATUS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    RESOLVEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RESOLVEDBY = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OperationalAlerts", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "PromotionRedemptions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PROMOTIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EMAILHASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    REDEEMEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromotionRedemptions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PromotionRedemptions_EditionPromotions_PROMOTIONID",
                        column: x => x.PROMOTIONID,
                        principalTable: "EditionPromotions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_STRIPECOUPONID",
                table: "EditionPromotions",
                column: "STRIPECOUPONID");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_SYNCSTATUS",
                table: "EditionPromotions",
                column: "SYNCSTATUS");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_CREATEDAT",
                table: "OperationalAlerts",
                column: "CREATEDAT");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_SEVERITY",
                table: "OperationalAlerts",
                column: "SEVERITY");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_STATUS",
                table: "OperationalAlerts",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_OperationalAlerts_TYPE",
                table: "OperationalAlerts",
                column: "TYPE");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_PROMOTIONID",
                table: "PromotionRedemptions",
                column: "PROMOTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_PROMOTIONID_EMAILHASH",
                table: "PromotionRedemptions",
                columns: new[] { "PROMOTIONID", "EMAILHASH" });

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_REDEEMEDAT",
                table: "PromotionRedemptions",
                column: "REDEEMEDAT");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionRedemptions_TENANTID",
                table: "PromotionRedemptions",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OperationalAlerts");

            migrationBuilder.DropTable(
                name: "PromotionRedemptions");

            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_STRIPECOUPONID",
                table: "EditionPromotions");

            migrationBuilder.DropIndex(
                name: "IX_EditionPromotions_SYNCSTATUS",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "STRIPEPRODUCTID",
                table: "Editions");

            migrationBuilder.DropColumn(
                name: "DURATIONMONTHS",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "DURATIONTYPE",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "LASTSYNCEDAT",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "STRIPECOUPONID",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "STRIPEPROMOTIONCODEID",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "SYNCERROR",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "SYNCSTATUS",
                table: "EditionPromotions");

            migrationBuilder.DropColumn(
                name: "STRIPEPRICEID",
                table: "EditionPrices");
        }
    }
}
