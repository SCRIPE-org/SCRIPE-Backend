using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddNewEnterpriseFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "CURRENTPERIODEND",
                table: "TenantSubscriptions",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "CURRENTPERIODSTART",
                table: "TenantSubscriptions",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DUNNINGATTEMPT",
                table: "TenantSubscriptions",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "LASTPAYMENTATTEMPTAT",
                table: "TenantSubscriptions",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LASTPAYMENTFAILUREREASON",
                table: "TenantSubscriptions",
                type: "VARCHAR2(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "NEXTRETRYAT",
                table: "TenantSubscriptions",
                type: "TIMESTAMP",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "STRIPECUSTOMERID",
                table: "TenantSubscriptions",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "STRIPEINVOICEID",
                table: "TenantSubscriptions",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "STRIPEPAYMENTINTENTID",
                table: "TenantSubscriptions",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "STRIPEPRICEID",
                table: "TenantSubscriptions",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "STRIPEPRODUCTID",
                table: "TenantSubscriptions",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "STRIPESUBSCRIPTIONID",
                table: "TenantSubscriptions",
                type: "VARCHAR2(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Invoices",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INVOICENUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    SOURCE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    INVOICEDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISSUEDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    DUEDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SCOPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBTOTAL = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TAXAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DISCOUNTAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TOTALAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    PLATFORMFEE = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    PAIDAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    PAIDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    STRIPEINVOICEID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    STRIPEPAYMENTINTENTID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    STRIPEHOSTEDURL = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    STRIPEINVOICEURL = table.Column<string>(type: "CLOB", nullable: true),
                    STRIPEPDFURL = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    STRIPEINVOICEPDF = table.Column<string>(type: "CLOB", nullable: true),
                    BRANDEDPDFPATH = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    COMPANYNAME = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    COMPANYADDRESS = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    VATID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    TAXREGISTRATIONNUMBER = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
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
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "ModuleFeatureDefinitions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    MODULE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DISPLAYNAMEEN = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: false),
                    DISPLAYNAMEAR = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: false),
                    DESCRIPTIONEN = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    DESCRIPTIONAR = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    TYPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    DEFAULTVALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    ISENFORCEABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    UNIT = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISSYSTEMDEFINED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_ModuleFeatureDefinitions", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "PlatformRevenueRecords",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    USERSUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STRIPECHARGEID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    GROSSAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    PLATFORMFEEAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    NETTOTENANT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    TRANSACTIONDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COMMISSIONPERCENT = table.Column<decimal>(type: "decimal(5,2)", nullable: false),
                    COMMISSIONFIXED = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    COMMISSIONSOURCE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformRevenueRecords", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "ProcessedWebhookEvents",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PROVIDER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    EVENTID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    EVENTTYPE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    PROCESSEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    SUCCEEDED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    RAWPAYLOAD = table.Column<string>(type: "CLOB", nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ProcessedWebhookEvents", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "TenantPaymentConfigurations",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MODE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    STRIPECONNECTEDACCOUNTID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    CONNECTEDACCOUNTSTATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    ONBOARDINGCOMPLETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CHARGESENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    PAYOUTSENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    COMMISSIONPERCENT = table.Column<decimal>(type: "decimal(5,2)", nullable: true),
                    COMMISSIONFIXED = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    PAYOUTSCHEDULE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    STATEMENTDESCRIPTOR = table.Column<string>(type: "VARCHAR2(22)", maxLength: 22, nullable: true),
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
                    table.PrimaryKey("PK_TenantPaymentConfigurations", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlans",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    PRICE = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    BILLINGCYCLE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDEFAULT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PAYMENTMODE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    STRIPEPRODUCTID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    STRIPEPRICEID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    TRIALDAYS = table.Column<int>(type: "NUMBER(10)", nullable: true),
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
                    table.PrimaryKey("PK_TenantPlans", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "UsageRecords",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FEATUREKEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    QUANTITY = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    PERIODSTART = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PERIODEND = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    RECORDEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsageRecords", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "UserPlanOverrides",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FEATUREKEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    VALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_UserPlanOverrides", x => x.ID);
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
                    TOTALPRICE = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TAXRATE = table.Column<decimal>(type: "decimal(5,2)", nullable: false),
                    TAXAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TAXCODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    LINETOTAL = table.Column<decimal>(type: "DECIMAL(18, 2)", nullable: false),
                    EDITIONNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    PLANNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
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
                name: "TenantPlanFeatures",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTPLANID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FEATUREKEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    VALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    ISINCLUDED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantPlanFeatures", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TenantPlanFeatures_TenantPlans_TENANTPLANID",
                        column: x => x.TENANTPLANID,
                        principalTable: "TenantPlans",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UserSubscriptions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTPLANID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    STARTDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ENDDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TRIALENDSAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    AMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    STRIPECUSTOMERID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    STRIPESUBSCRIPTIONID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    SOURCE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    ASSIGNEDBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ASSIGNEDBY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DUNNINGATTEMPT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CURRENTPERIODSTART = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CURRENTPERIODEND = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_UserSubscriptions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_UserSubscriptions_TenantPlans_TENANTPLANID",
                        column: x => x.TENANTPLANID,
                        principalTable: "TenantPlans",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_InvoiceLineItems_INVOICEID",
                table: "InvoiceLineItems",
                column: "INVOICEID");

            migrationBuilder.CreateIndex(
                name: "IX_Invoices_INVOICENUMBER",
                table: "Invoices",
                column: "INVOICENUMBER",
                unique: true);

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
                name: "IX_Invoices_TENANTID_INVOICEDATE",
                table: "Invoices",
                columns: new[] { "TENANTID", "INVOICEDATE" });

            migrationBuilder.CreateIndex(
                name: "IX_ModuleFeatureDefinitions_KEY",
                table: "ModuleFeatureDefinitions",
                column: "KEY",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ModuleFeatureDefinitions_MODULE",
                table: "ModuleFeatureDefinitions",
                column: "MODULE");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformRevenueRecords_STRIPECHARGEID",
                table: "PlatformRevenueRecords",
                column: "STRIPECHARGEID");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformRevenueRecords_TENANTID",
                table: "PlatformRevenueRecords",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformRevenueRecords_TENANTID_TRANSACTIONDATE",
                table: "PlatformRevenueRecords",
                columns: new[] { "TENANTID", "TRANSACTIONDATE" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformRevenueRecords_TRANSACTIONDATE",
                table: "PlatformRevenueRecords",
                column: "TRANSACTIONDATE");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessedWebhookEvents_PROCESSEDAT",
                table: "ProcessedWebhookEvents",
                column: "PROCESSEDAT");

            migrationBuilder.CreateIndex(
                name: "IX_ProcessedWebhookEvents_PROVIDER_EVENTID",
                table: "ProcessedWebhookEvents",
                columns: new[] { "PROVIDER", "EVENTID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentConfigurations_STRIPECONNECTEDACCOUNTID",
                table: "TenantPaymentConfigurations",
                column: "STRIPECONNECTEDACCOUNTID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentConfigurations_TENANTID",
                table: "TenantPaymentConfigurations",
                column: "TENANTID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TENANTPLANID",
                table: "TenantPlanFeatures",
                column: "TENANTPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TENANTPLANID_FEATUREKEY",
                table: "TenantPlanFeatures",
                columns: new[] { "TENANTPLANID", "FEATUREKEY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_TENANTID",
                table: "TenantPlans",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_TENANTID_ISACTIVE",
                table: "TenantPlans",
                columns: new[] { "TENANTID", "ISACTIVE" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_TENANTID_ISDEFAULT",
                table: "TenantPlans",
                columns: new[] { "TENANTID", "ISDEFAULT" });

            migrationBuilder.CreateIndex(
                name: "IX_UsageRecords_RECORDEDAT",
                table: "UsageRecords",
                column: "RECORDEDAT");

            migrationBuilder.CreateIndex(
                name: "IX_UsageRecords_TENANTID_FEATUREKEY_PERIODSTART",
                table: "UsageRecords",
                columns: new[] { "TENANTID", "FEATUREKEY", "PERIODSTART" });

            migrationBuilder.CreateIndex(
                name: "IX_UsageRecords_TENANTID_USERID_FEATUREKEY_PERIODSTART",
                table: "UsageRecords",
                columns: new[] { "TENANTID", "USERID", "FEATUREKEY", "PERIODSTART" });

            migrationBuilder.CreateIndex(
                name: "IX_UserPlanOverrides_EXPIRESAT",
                table: "UserPlanOverrides",
                column: "EXPIRESAT");

            migrationBuilder.CreateIndex(
                name: "IX_UserPlanOverrides_USERID_TENANTID",
                table: "UserPlanOverrides",
                columns: new[] { "USERID", "TENANTID" });

            migrationBuilder.CreateIndex(
                name: "IX_UserPlanOverrides_USERID_TENANTID_FEATUREKEY",
                table: "UserPlanOverrides",
                columns: new[] { "USERID", "TENANTID", "FEATUREKEY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_STRIPESUBSCRIPTIONID",
                table: "UserSubscriptions",
                column: "STRIPESUBSCRIPTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_TENANTID",
                table: "UserSubscriptions",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_TENANTID_TENANTPLANID_STATUS",
                table: "UserSubscriptions",
                columns: new[] { "TENANTID", "TENANTPLANID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_TENANTPLANID",
                table: "UserSubscriptions",
                column: "TENANTPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_USERID_TENANTID",
                table: "UserSubscriptions",
                columns: new[] { "USERID", "TENANTID" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "InvoiceLineItems");

            migrationBuilder.DropTable(
                name: "ModuleFeatureDefinitions");

            migrationBuilder.DropTable(
                name: "PlatformRevenueRecords");

            migrationBuilder.DropTable(
                name: "ProcessedWebhookEvents");

            migrationBuilder.DropTable(
                name: "TenantPaymentConfigurations");

            migrationBuilder.DropTable(
                name: "TenantPlanFeatures");

            migrationBuilder.DropTable(
                name: "UsageRecords");

            migrationBuilder.DropTable(
                name: "UserPlanOverrides");

            migrationBuilder.DropTable(
                name: "UserSubscriptions");

            migrationBuilder.DropTable(
                name: "Invoices");

            migrationBuilder.DropTable(
                name: "TenantPlans");

            migrationBuilder.DropColumn(
                name: "CURRENTPERIODEND",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "CURRENTPERIODSTART",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "DUNNINGATTEMPT",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "LASTPAYMENTATTEMPTAT",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "LASTPAYMENTFAILUREREASON",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "NEXTRETRYAT",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "STRIPECUSTOMERID",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "STRIPEINVOICEID",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "STRIPEPAYMENTINTENTID",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "STRIPEPRICEID",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "STRIPEPRODUCTID",
                table: "TenantSubscriptions");

            migrationBuilder.DropColumn(
                name: "STRIPESUBSCRIPTIONID",
                table: "TenantSubscriptions");
        }
    }
}
