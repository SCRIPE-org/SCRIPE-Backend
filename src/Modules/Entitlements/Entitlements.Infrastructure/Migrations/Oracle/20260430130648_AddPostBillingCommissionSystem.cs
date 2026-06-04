using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddPostBillingCommissionSystem : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "COMMISSIONINVOICEGRACEDAYS",
                table: "ConnectPlatformSettings",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "COMMISSIONINVOICETHRESHOLDAMOUNT",
                table: "ConnectPlatformSettings",
                type: "decimal(10,2)",
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "CommissionInvoices",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    INVOICENUMBER = table.Column<string>(type: "VARCHAR2(30)", maxLength: 30, nullable: false),
                    SEQUENCENUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PERIODSTART = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PERIODEND = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    TOTALCOMMISSION = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 4, nullable: false),
                    CURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    DUEDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PAIDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CHARGEGATEWAY = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    CHARGEGATEWAYTXID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    AUTOCHARGEATTEMPTS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LASTCHARGEATTEMPTAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LASTCHARGEFAILUREREASON = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    NEXTRETRYAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TRIGGER = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionInvoices", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "GatewayPriceMappings",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITIONPRICEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GATEWAY = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    GATEWAYPRODUCTID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    GATEWAYPLANID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    GATEWAYMETADATA = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LASTVERIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_GatewayPriceMappings", x => x.ID);
                    table.ForeignKey(
                        name: "FK_GatewayPriceMappings_EditionPrices_EDITIONPRICEID",
                        column: x => x.EDITIONPRICEID,
                        principalTable: "EditionPrices",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CommissionLedgerEntries",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERSUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYMENTTRANSACTIONID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    COMMISSIONINVOICEID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    GATEWAY = table.Column<string>(type: "NVARCHAR2(30)", maxLength: 30, nullable: false),
                    GATEWAYTRANSACTIONID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    GROSSAMOUNT = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 4, nullable: false),
                    COMMISSIONRATE = table.Column<decimal>(type: "decimal(5,4)", precision: 5, scale: 4, nullable: false),
                    COMMISSIONAMOUNT = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 4, nullable: false),
                    CURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    COMMISSIONINVOICEID1 = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CommissionLedgerEntries", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CommissionLedgerEntries_CommissionInvoices_COMMISSIONINVOICEID",
                        column: x => x.COMMISSIONINVOICEID,
                        principalTable: "CommissionInvoices",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_CommissionLedgerEntries_CommissionInvoices_COMMISSIONINVOICEID1",
                        column: x => x.COMMISSIONINVOICEID1,
                        principalTable: "CommissionInvoices",
                        principalColumn: "ID");
                });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionInvoices_INVOICENUMBER",
                table: "CommissionInvoices",
                column: "INVOICENUMBER",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionInvoices_STATUS_NEXTRETRYAT",
                table: "CommissionInvoices",
                columns: new[] { "STATUS", "NEXTRETRYAT" });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionInvoices_TENANTID_STATUS",
                table: "CommissionInvoices",
                columns: new[] { "TENANTID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_COMMISSIONINVOICEID",
                table: "CommissionLedgerEntries",
                column: "COMMISSIONINVOICEID");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_COMMISSIONINVOICEID1",
                table: "CommissionLedgerEntries",
                column: "COMMISSIONINVOICEID1");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_GATEWAYTRANSACTIONID",
                table: "CommissionLedgerEntries",
                column: "GATEWAYTRANSACTIONID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_STATUS",
                table: "CommissionLedgerEntries",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_CommissionLedgerEntries_TENANTID_STATUS",
                table: "CommissionLedgerEntries",
                columns: new[] { "TENANTID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_GatewayPriceMappings_EDITIONPRICEID_GATEWAY",
                table: "GatewayPriceMappings",
                columns: new[] { "EDITIONPRICEID", "GATEWAY" },
                unique: true,
                filter: "[IsActive] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_GatewayPriceMappings_GATEWAYPLANID",
                table: "GatewayPriceMappings",
                column: "GATEWAYPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_GatewayPriceMappings_GATEWAYPRODUCTID",
                table: "GatewayPriceMappings",
                column: "GATEWAYPRODUCTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CommissionLedgerEntries");

            migrationBuilder.DropTable(
                name: "GatewayPriceMappings");

            migrationBuilder.DropTable(
                name: "CommissionInvoices");

            migrationBuilder.DropColumn(
                name: "COMMISSIONINVOICEGRACEDAYS",
                table: "ConnectPlatformSettings");

            migrationBuilder.DropColumn(
                name: "COMMISSIONINVOICETHRESHOLDAMOUNT",
                table: "ConnectPlatformSettings");
        }
    }
}
