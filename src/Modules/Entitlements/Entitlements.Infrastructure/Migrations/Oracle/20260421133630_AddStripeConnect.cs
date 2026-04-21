using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddStripeConnect : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "CONNECTCOMMISSIONRATE",
                table: "Editions",
                type: "decimal(5,4)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TenantStripeAccounts",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STRIPEACCOUNTID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: false),
                    ACCOUNTTYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ONBOARDINGSTATUS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    CHARGESENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PAYOUTSENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ONBOARDINGCOMPLETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DISABLEDREASON = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    DEFAULTCURRENCY = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: true),
                    COUNTRY = table.Column<string>(type: "VARCHAR2(2)", maxLength: 2, nullable: true),
                    COMMISSIONRATE = table.Column<decimal>(type: "decimal(5,4)", nullable: true),
                    PAYOUTDELAYDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LASTPAYOUTAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TOTALPAYOUTSAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TOTALPAYOUTSCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_TenantStripeAccounts", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "PlatformCommissions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERSUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTSTRIPEACCOUNTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STRIPEPAYMENTINTENTID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: false),
                    STRIPETRANSFERID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    STRIPECHARGEID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    GROSSAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    COMMISSIONAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    COMMISSIONRATE = table.Column<decimal>(type: "decimal(5,4)", nullable: false),
                    NETAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    COLLECTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REFUNDEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REFUNDEDAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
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
                    table.PrimaryKey("PK_PlatformCommissions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PlatformCommissions_TenantStripeAccounts_TENANTSTRIPEACCOUNTID",
                        column: x => x.TENANTSTRIPEACCOUNTID,
                        principalTable: "TenantStripeAccounts",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PlatformCommissions_UserSubscriptions_USERSUBSCRIPTIONID",
                        column: x => x.USERSUBSCRIPTIONID,
                        principalTable: "UserSubscriptions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_ISDELETED",
                table: "PlatformCommissions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_STATUS",
                table: "PlatformCommissions",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_STRIPEPAYMENTINTENTID",
                table: "PlatformCommissions",
                column: "STRIPEPAYMENTINTENTID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_TENANTID",
                table: "PlatformCommissions",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_TENANTID_CREATEDAT",
                table: "PlatformCommissions",
                columns: new[] { "TENANTID", "CREATEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_TENANTSTRIPEACCOUNTID",
                table: "PlatformCommissions",
                column: "TENANTSTRIPEACCOUNTID");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformCommissions_USERSUBSCRIPTIONID",
                table: "PlatformCommissions",
                column: "USERSUBSCRIPTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_ISDELETED",
                table: "TenantStripeAccounts",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_ONBOARDINGSTATUS",
                table: "TenantStripeAccounts",
                column: "ONBOARDINGSTATUS");

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_STRIPEACCOUNTID",
                table: "TenantStripeAccounts",
                column: "STRIPEACCOUNTID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantStripeAccounts_TENANTID",
                table: "TenantStripeAccounts",
                column: "TENANTID",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlatformCommissions");

            migrationBuilder.DropTable(
                name: "TenantStripeAccounts");

            migrationBuilder.DropColumn(
                name: "CONNECTCOMMISSIONRATE",
                table: "Editions");
        }
    }
}
