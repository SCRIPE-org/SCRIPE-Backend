using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddBillingEntities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "REFUNDTYPE",
                table: "TenantSubscriptions",
                type: "NVARCHAR2(50)",
                maxLength: 50,
                nullable: false,
                oldClrType: typeof(int),
                oldType: "NUMBER(10)");

            migrationBuilder.AddColumn<string>(
                name: "STRIPECUSTOMERID",
                table: "TenantSubscriptions",
                type: "VARCHAR2(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "STRIPESUBSCRIPTIONID",
                table: "TenantSubscriptions",
                type: "VARCHAR2(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Invoices",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INVOICENUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    CURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    SUBTOTAL = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DISCOUNTAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TAXAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TOTAL = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    DUEDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PAIDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    BILLINGCYCLE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    STRIPEINVOICEID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    STRIPEPAYMENTINTENTID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    PDFURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_Invoices", x => x.ID);
                    table.ForeignKey(
                        name: "FK_Invoices_TenantSubscriptions_SUBSCRIPTIONID",
                        column: x => x.SUBSCRIPTIONID,
                        principalTable: "TenantSubscriptions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "InvoiceLineItems",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    INVOICEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    QUANTITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    UNITPRICE = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TOTAL = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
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
                    table.PrimaryKey("PK_InvoiceLineItems", x => x.ID);
                    table.ForeignKey(
                        name: "FK_InvoiceLineItems_Invoices_INVOICEID",
                        column: x => x.INVOICEID,
                        principalTable: "Invoices",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PaymentTransactions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    INVOICEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GATEWAY = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    GATEWAYTRANSACTIONID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    GATEWAYCUSTOMERID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    AMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    FAILUREREASON = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    GATEWAYRESPONSE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    PROCESSEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REFUNDEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_PaymentTransactions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PaymentTransactions_Invoices_INVOICEID",
                        column: x => x.INVOICEID,
                        principalTable: "Invoices",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_STRIPESUBSCRIPTIONID",
                table: "TenantSubscriptions",
                column: "STRIPESUBSCRIPTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLineItems_INVOICEID",
                table: "InvoiceLineItems",
                column: "INVOICEID");

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLineItems_ISDELETED",
                table: "InvoiceLineItems",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_INVOICENUMBER",
                table: "Invoices",
                column: "INVOICENUMBER",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_ISDELETED",
                table: "Invoices",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_STATUS",
                table: "Invoices",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_STRIPEINVOICEID",
                table: "Invoices",
                column: "STRIPEINVOICEID");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_SUBSCRIPTIONID",
                table: "Invoices",
                column: "SUBSCRIPTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_TENANTID",
                table: "Invoices",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_GATEWAYTRANSACTIONID",
                table: "PaymentTransactions",
                column: "GATEWAYTRANSACTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_INVOICEID",
                table: "PaymentTransactions",
                column: "INVOICEID");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_ISDELETED",
                table: "PaymentTransactions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_STATUS",
                table: "PaymentTransactions",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentTransactions_TENANTID",
                table: "PaymentTransactions",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvoiceLineItems");

            migrationBuilder.DropTable(
                name: "PaymentTransactions");

            migrationBuilder.DropTable(
                name: "Invoices");

            migrationBuilder.DropIndex(
                name: "IX_TenantSubscriptions_STRIPESUBSCRIPTIONID",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "STRIPECUSTOMERID",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "STRIPESUBSCRIPTIONID",
                table: "TenantSubscriptions");

            migrationBuilder.AlterColumn<int>(
                name: "REFUNDTYPE",
                table: "TenantSubscriptions",
                type: "NUMBER(10)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "NVARCHAR2(50)",
                oldMaxLength: 50);
        }
    }
}
