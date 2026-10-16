using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the Init type.
    /// </summary>
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AnalyticsReportPreferences",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CADENCE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    EMAIL = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: false),
                    INCLUDETENANTBREAKDOWN = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    INCLUDECOHORTANALYSIS = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    INCLUDEHEALTHSCORES = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    INCLUDEFORECASTING = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: false),
                    LASTSENTAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_AnalyticsReportPreferences", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "AnalyticsSnapshots",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MONTH = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    MRRSTART = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MRREND = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MRRNEW = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MRREXPANSION = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MRRCONTRACTION = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MRRCHURN = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    MRRREACTIVATION = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ACTIVESUBSCRIPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    NEWSUBSCRIPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CHURNEDSUBSCRIPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRIALSUBSCRIPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRIALCONVERSIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTALREVENUE = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    ARPU = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(3)", maxLength: 3, nullable: false),
                    ADMINLOGINCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    USERLOGINCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ACTIVEUSERCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTALUSERCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    APICALLCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    HEALTHSCORE = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    PREVIOUSHEALTHSCORE = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    ATRISKNOTIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_AnalyticsSnapshots", x => x.ID);
                });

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
                name: "ConnectPlatformSettings",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GLOBALCOMMISSIONRATE = table.Column<decimal>(type: "decimal(5,4)", nullable: false),
                    DEFAULTPAYOUTDELAYDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONNECTENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    COMMISSIONINVOICETHRESHOLDAMOUNT = table.Column<decimal>(type: "decimal(10,2)", nullable: false),
                    COMMISSIONINVOICEGRACEDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_ConnectPlatformSettings", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "DUNNINGNOTIFICATIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAGE = table.Column<string>(type: "CLOB", nullable: false),
                    SENTAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    SENTTOEMAIL = table.Column<string>(type: "CLOB", nullable: true),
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
                    table.PrimaryKey("PK_DUNNINGNOTIFICATIONS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "EditionCategories",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DISPLAYNAMEEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DISPLAYNAMEAR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_EditionCategories", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "Features",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DISPLAYNAMEEN = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    DISPLAYNAMEAR = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    VALUETYPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    DEFAULTVALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    MODULE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISVISIBLEINUI = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISMARKETINGONLY = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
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
                    table.PrimaryKey("PK_Features", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "QuotaCounters",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESOURCETYPE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    USED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    RESERVED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAX = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    POOLROOTTENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    POOLMAX = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_QuotaCounters", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "TenantFeatureDefinitions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DISPLAYNAMEEN = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    DISPLAYNAMEAR = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    VALUETYPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    DEFAULTVALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_TenantFeatureDefinitions", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "TenantPaymentGateways",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GATEWAY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDEFAULT = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ENCRYPTEDAPIKEY = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ENCRYPTEDSECRETKEY = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ENCRYPTEDWEBHOOKSECRET = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    MERCHANTID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    DISPLAYLABEL = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    ISTESTMODE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISVERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    LASTVERIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_TenantPaymentGateways", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlans",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DISPLAYNAMEEN = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    DISPLAYNAMEAR = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    TAGLINE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    STATUS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ISPUBLIC = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISRETIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    BADGETEXT = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    COLOR = table.Column<string>(type: "VARCHAR2(20)", maxLength: 20, nullable: true),
                    ICONNAME = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    MAXSUBSCRIBERS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    MAXUSERS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ALLOWMONTHLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOWYEARLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOWLIFETIME = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOWTRIAL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISSELFSERVICEENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISCONTACTSALESONLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TRIALDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRIALISFREE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TRIALDISCOUNTPERCENT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GRACEPERIODDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FALLBACKPLANID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TIERLEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CURRENTVERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.ForeignKey(
                        name: "FK_TenantPlans_TenantPlans_FALLBACKPLANID",
                        column: x => x.FALLBACKPLANID,
                        principalTable: "TenantPlans",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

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
                name: "TrialNotifications",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAGE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    SENTAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    SENTTOEMAIL = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: true),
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
                    table.PrimaryKey("PK_TrialNotifications", x => x.ID);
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
                });

            migrationBuilder.CreateTable(
                name: "Editions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DISPLAYNAMEEN = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    DISPLAYNAMEAR = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    TAGLINE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    RECOMMENDATIONLABELS = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISRETIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EDITIONCATEGORYID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TIERLEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CREATEDBYTENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FALLBACKEDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OVERFLOWPOLICY = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false, defaultValue: "Block"),
                    ALLOWMONTHLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOWYEARLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOWLIFETIME = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOWTRIAL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISSELFSERVICEENABLED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISCONTACTSALESONLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TRIALDURATIONDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRIALISFREE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TRIALDISCOUNTPERCENT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GRACEPERIODDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAXACTIVESUBSCRIPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: -1),
                    CONNECTCOMMISSIONRATE = table.Column<decimal>(type: "decimal(5,4)", nullable: true),
                    CURRENTVERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_Editions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_Editions_EditionCategories_EDITIONCATEGORYID",
                        column: x => x.EDITIONCATEGORYID,
                        principalTable: "EditionCategories",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_Editions_Editions_FALLBACKEDITIONID",
                        column: x => x.FALLBACKEDITIONID,
                        principalTable: "Editions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TenantFeatureOverrides",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FEATUREID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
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
                    table.PrimaryKey("PK_TenantFeatureOverrides", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TenantFeatureOverrides_Features_FEATUREID",
                        column: x => x.FEATUREID,
                        principalTable: "Features",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanFeatures",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTPLANID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTFEATUREDEFINITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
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
                        name: "FK_TenantPlanFeatures_TenantFeatureDefinitions_TENANTFEATUREDEFINITIONID",
                        column: x => x.TENANTFEATUREDEFINITIONID,
                        principalTable: "TenantFeatureDefinitions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TenantPlanFeatures_TenantPlans_TENANTPLANID",
                        column: x => x.TENANTPLANID,
                        principalTable: "TenantPlans",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanPrices",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTPLANID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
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
                    table.PrimaryKey("PK_TenantPlanPrices", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TenantPlanPrices_TenantPlans_TENANTPLANID",
                        column: x => x.TENANTPLANID,
                        principalTable: "TenantPlans",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanPromotions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTPLANID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DISCOUNTTYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    DISCOUNTVALUE = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    MAXREDEMPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    CURRENTREDEMPTIONS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STARTSAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MINIMUMAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    APPLICABLECYCLES = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ISAUTOAPPLIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISSTACKABLE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_TenantPlanPromotions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TenantPlanPromotions_TenantPlans_TENANTPLANID",
                        column: x => x.TENANTPLANID,
                        principalTable: "TenantPlans",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "TenantPlanVersions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTPLANID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSIONNUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CHANGENOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    FEATUREVALUESJSON = table.Column<string>(type: "CLOB", nullable: false),
                    PRICINGSNAPSHOTJSON = table.Column<string>(type: "CLOB", nullable: true),
                    STATUS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    PUBLISHEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ARCHIVEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_TenantPlanVersions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TenantPlanVersions_TenantPlans_TENANTPLANID",
                        column: x => x.TENANTPLANID,
                        principalTable: "TenantPlans",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "EditionFeatures",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FEATUREID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    DISPLAYLABELEN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    DISPLAYLABELAR = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    ISHIGHLIGHT = table.Column<bool>(type: "NUMBER(1)", nullable: false, defaultValue: false),
                    HIGHLIGHTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EditionFeatures", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EditionFeatures_Editions_EDITIONID",
                        column: x => x.EDITIONID,
                        principalTable: "Editions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_EditionFeatures_Features_FEATUREID",
                        column: x => x.FEATUREID,
                        principalTable: "Features",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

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

            migrationBuilder.CreateTable(
                name: "EditionVersions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSIONNUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CHANGENOTES = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    ROLLOUTSTRATEGY = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    SCHEDULEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANARYPERCENTAGE = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    FEATUREVALUESJSON = table.Column<string>(type: "CLOB", nullable: false),
                    PRICINGSNAPSHOTJSON = table.Column<string>(type: "CLOB", maxLength: 8000, nullable: true),
                    COMPLETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANCELEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_EditionVersions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_EditionVersions_Editions_EDITIONID",
                        column: x => x.EDITIONID,
                        principalTable: "Editions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantSubscriptions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    STARTDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ENDDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TRIALENDSAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    GRACEPERIODENDSAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRYBEHAVIOR = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    DOWNGRADEDFROMEDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DOWNGRADEDFROMTYPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: true),
                    DOWNGRADEDFROMENDDATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DOWNGRADEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SUSPENSIONREASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    BASEAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ADJUSTMENTAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TOTALAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    TOTALAMOUNTUSD = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    EXCHANGERATETOUSD = table.Column<decimal>(type: "decimal(18,6)", nullable: false),
                    APPLIEDPROMOTIONID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    APPLIEDPROMOCODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    APPLIEDPROMOTIONNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    PROMOTIONDISCOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    PAYMENTGATEWAY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GATEWAYCUSTOMERID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    GATEWAYSUBSCRIPTIONID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    PROMOTIONEXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REFUNDTYPE = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    REFUNDAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    REFUNDEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REFUNDREASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CONCURRENCYSTAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_TenantSubscriptions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_Editions_DOWNGRADEDFROMEDITIONID",
                        column: x => x.DOWNGRADEDFROMEDITIONID,
                        principalTable: "Editions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_TenantSubscriptions_Editions_EDITIONID",
                        column: x => x.EDITIONID,
                        principalTable: "Editions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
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

            migrationBuilder.CreateTable(
                name: "UserSubscriptions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USERID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTPLANID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    STARTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANCELLEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TRIALENDSAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISAUTORENEW = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EXTERNALREF = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    TENANTPLANVERSIONNUMBER = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    PROMOTIONID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PROMOTIONCODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    DISCOUNTAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    ORIGINALPRICE = table.Column<decimal>(type: "decimal(18,2)", nullable: true),
                    PAYMENTMETHOD = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    EXTERNALPAYMENTID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    GRACEPERIODENDSAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SUSPENDEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISSELFSERVICE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UserSubscriptions", x => x.ID);
                    table.ForeignKey(
                        name: "FK_UserSubscriptions_TenantPlanPromotions_PROMOTIONID",
                        column: x => x.PROMOTIONID,
                        principalTable: "TenantPlanPromotions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_UserSubscriptions_TenantPlans_TENANTPLANID",
                        column: x => x.TENANTPLANID,
                        principalTable: "TenantPlans",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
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
                name: "Invoices",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INVOICENUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    SEQUENCENUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false)
                        .Annotation("Oracle:Identity", "START WITH 1 INCREMENT BY 1"),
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
                name: "TRIALSNAPSHOTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMINCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ROLECOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBTENANTCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    USERGROUPCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CAPTUREDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_TRIALSNAPSHOTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TRIALSNAPSHOTS_TenantSubscriptions_SUBSCRIPTIONID",
                        column: x => x.SUBSCRIPTIONID,
                        principalTable: "TenantSubscriptions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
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
                    INVOICEID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GATEWAY = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    GATEWAYTRANSACTIONID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    GATEWAYCUSTOMERID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    AMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CURRENCY = table.Column<string>(type: "NVARCHAR2(10)", maxLength: 10, nullable: false),
                    STATUS = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false),
                    FAILUREREASON = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    GATEWAYRESPONSE = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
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
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_ADMINID",
                table: "AnalyticsReportPreferences",
                column: "ADMINID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_CADENCE",
                table: "AnalyticsReportPreferences",
                column: "CADENCE");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsReportPreferences_ISDELETED",
                table: "AnalyticsReportPreferences",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_HEALTHSCORE",
                table: "AnalyticsSnapshots",
                column: "HEALTHSCORE");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_ISDELETED",
                table: "AnalyticsSnapshots",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_MONTH",
                table: "AnalyticsSnapshots",
                column: "MONTH");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_TENANTID",
                table: "AnalyticsSnapshots",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsSnapshots_TENANTID_MONTH",
                table: "AnalyticsSnapshots",
                columns: new[] { "TENANTID", "MONTH" },
                unique: true);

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
                name: "IX_ConnectPlatformSettings_ISDELETED",
                table: "ConnectPlatformSettings",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_EditionCategories_ISDELETED",
                table: "EditionCategories",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_EditionCategories_NAME",
                table: "EditionCategories",
                column: "NAME",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionCategories_SORTORDER",
                table: "EditionCategories",
                column: "SORTORDER");

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_EDITIONID",
                table: "EditionFeatures",
                column: "EDITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_EDITIONID_FEATUREID",
                table: "EditionFeatures",
                columns: new[] { "EDITIONID", "FEATUREID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_FEATUREID",
                table: "EditionFeatures",
                column: "FEATUREID");

            migrationBuilder.CreateIndex(
                name: "IX_EditionFeatures_ISDELETED",
                table: "EditionFeatures",
                column: "ISDELETED");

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
                name: "IX_EditionPromotions_EDITIONID",
                table: "EditionPromotions",
                column: "EDITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_EDITIONID_PROMOCODE",
                table: "EditionPromotions",
                columns: new[] { "EDITIONID", "PROMOCODE" },
                unique: true,
                filter: "\"PROMOCODE\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_ISACTIVE",
                table: "EditionPromotions",
                column: "ISACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_EditionPromotions_ISDELETED",
                table: "EditionPromotions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_CREATEDBYTENANTID",
                table: "Editions",
                column: "CREATEDBYTENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_EDITIONCATEGORYID",
                table: "Editions",
                column: "EDITIONCATEGORYID");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_FALLBACKEDITIONID",
                table: "Editions",
                column: "FALLBACKEDITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_ISDELETED",
                table: "Editions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_ISRETIRED",
                table: "Editions",
                column: "ISRETIRED");

            migrationBuilder.CreateIndex(
                name: "IX_Editions_NAME",
                table: "Editions",
                column: "NAME",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_EDITIONID_VERSIONNUMBER",
                table: "EditionVersions",
                columns: new[] { "EDITIONID", "VERSIONNUMBER" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_ISDELETED",
                table: "EditionVersions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_EditionVersions_STATUS",
                table: "EditionVersions",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_Features_CATEGORY",
                table: "Features",
                column: "CATEGORY");

            migrationBuilder.CreateIndex(
                name: "IX_Features_ISDELETED",
                table: "Features",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_Features_MODULE",
                table: "Features",
                column: "MODULE");

            migrationBuilder.CreateIndex(
                name: "IX_Features_NAME",
                table: "Features",
                column: "NAME",
                unique: true);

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
                name: "IX_OverrideCostAdjustments_ISDELETED",
                table: "OverrideCostAdjustments",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_OVERRIDEID",
                table: "OverrideCostAdjustments",
                column: "OVERRIDEID",
                unique: true);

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
                name: "IX_QuotaCounters_ISDELETED",
                table: "QuotaCounters",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_POOLROOTTENANTID",
                table: "QuotaCounters",
                column: "POOLROOTTENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_POOLROOTTENANTID_RESOURCETYPE_ISDELETED",
                table: "QuotaCounters",
                columns: new[] { "POOLROOTTENANTID", "RESOURCETYPE", "ISDELETED" });

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_TENANTID",
                table: "QuotaCounters",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_TENANTID_RESOURCETYPE",
                table: "QuotaCounters",
                columns: new[] { "TENANTID", "RESOURCETYPE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_ISDELETED",
                table: "TenantFeatureDefinitions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_TENANTID",
                table: "TenantFeatureDefinitions",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureDefinitions_TENANTID_KEY",
                table: "TenantFeatureDefinitions",
                columns: new[] { "TENANTID", "KEY" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_FEATUREID",
                table: "TenantFeatureOverrides",
                column: "FEATUREID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_ISDELETED",
                table: "TenantFeatureOverrides",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_TENANTID",
                table: "TenantFeatureOverrides",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantFeatureOverrides_TENANTID_FEATUREID",
                table: "TenantFeatureOverrides",
                columns: new[] { "TENANTID", "FEATUREID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentGateways_TENANTID_GATEWAY",
                table: "TenantPaymentGateways",
                columns: new[] { "TENANTID", "GATEWAY" },
                unique: true,
                filter: "\"IsDeleted\" = 0");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TENANTFEATUREDEFINITIONID",
                table: "TenantPlanFeatures",
                column: "TENANTFEATUREDEFINITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TENANTPLANID",
                table: "TenantPlanFeatures",
                column: "TENANTPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TENANTPLANID_TENANTFEATUREDEFINITIONID",
                table: "TenantPlanFeatures",
                columns: new[] { "TENANTPLANID", "TENANTFEATUREDEFINITIONID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPrices_TENANTPLANID",
                table: "TenantPlanPrices",
                column: "TENANTPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPrices_TENANTPLANID_CURRENCY_BILLINGCYCLE",
                table: "TenantPlanPrices",
                columns: new[] { "TENANTPLANID", "CURRENCY", "BILLINGCYCLE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_ISDELETED",
                table: "TenantPlanPromotions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_TENANTID",
                table: "TenantPlanPromotions",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_TENANTID_CODE",
                table: "TenantPlanPromotions",
                columns: new[] { "TENANTID", "CODE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanPromotions_TENANTPLANID",
                table: "TenantPlanPromotions",
                column: "TENANTPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_FALLBACKPLANID",
                table: "TenantPlans",
                column: "FALLBACKPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_ISACTIVE",
                table: "TenantPlans",
                column: "ISACTIVE");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_ISDELETED",
                table: "TenantPlans",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_ISPUBLIC",
                table: "TenantPlans",
                column: "ISPUBLIC");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_STATUS",
                table: "TenantPlans",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_TENANTID",
                table: "TenantPlans",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_TENANTID_NAME",
                table: "TenantPlans",
                columns: new[] { "TENANTID", "NAME" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlans_TENANTID_SORTORDER",
                table: "TenantPlans",
                columns: new[] { "TENANTID", "SORTORDER" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_ISDELETED",
                table: "TenantPlanVersions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_STATUS",
                table: "TenantPlanVersions",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_TENANTPLANID",
                table: "TenantPlanVersions",
                column: "TENANTPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanVersions_TENANTPLANID_VERSIONNUMBER",
                table: "TenantPlanVersions",
                columns: new[] { "TENANTPLANID", "VERSIONNUMBER" },
                unique: true);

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

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_DOWNGRADEDFROMEDITIONID",
                table: "TenantSubscriptions",
                column: "DOWNGRADEDFROMEDITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_EDITIONID",
                table: "TenantSubscriptions",
                column: "EDITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_GATEWAYSUBSCRIPTIONID",
                table: "TenantSubscriptions",
                column: "GATEWAYSUBSCRIPTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_GRACEPERIODENDSAT",
                table: "TenantSubscriptions",
                column: "GRACEPERIODENDSAT");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_ISDELETED",
                table: "TenantSubscriptions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_TENANTID",
                table: "TenantSubscriptions",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_TENANTID_TYPE_STATUS",
                table: "TenantSubscriptions",
                columns: new[] { "TENANTID", "TYPE", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_TRIALENDSAT",
                table: "TenantSubscriptions",
                column: "TRIALENDSAT");

            migrationBuilder.CreateIndex(
                name: "IX_TrialNotifications_ISDELETED",
                table: "TrialNotifications",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TrialNotifications_SUBSCRIPTIONID_STAGE",
                table: "TrialNotifications",
                columns: new[] { "SUBSCRIPTIONID", "STAGE" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TrialNotifications_TENANTID",
                table: "TrialNotifications",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TRIALSNAPSHOTS_SUBSCRIPTIONID",
                table: "TRIALSNAPSHOTS",
                column: "SUBSCRIPTIONID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_EXPIRESAT",
                table: "UserSubscriptions",
                column: "EXPIRESAT");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_ISDELETED",
                table: "UserSubscriptions",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_PROMOTIONID",
                table: "UserSubscriptions",
                column: "PROMOTIONID");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_STATUS",
                table: "UserSubscriptions",
                column: "STATUS");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_TENANTID",
                table: "UserSubscriptions",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_TENANTPLANID",
                table: "UserSubscriptions",
                column: "TENANTPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_TRIALENDSAT",
                table: "UserSubscriptions",
                column: "TRIALENDSAT");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_USERID",
                table: "UserSubscriptions",
                column: "USERID");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_USERID_TENANTID_STATUS",
                table: "UserSubscriptions",
                columns: new[] { "USERID", "TENANTID", "STATUS" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnalyticsReportPreferences");

            migrationBuilder.DropTable(
                name: "AnalyticsSnapshots");

            migrationBuilder.DropTable(
                name: "CommissionLedgerEntries");

            migrationBuilder.DropTable(
                name: "ConnectPlatformSettings");

            migrationBuilder.DropTable(
                name: "DUNNINGNOTIFICATIONS");

            migrationBuilder.DropTable(
                name: "EditionFeatures");

            migrationBuilder.DropTable(
                name: "EditionPromotions");

            migrationBuilder.DropTable(
                name: "EditionVersions");

            migrationBuilder.DropTable(
                name: "GatewayPriceMappings");

            migrationBuilder.DropTable(
                name: "InvoiceLineItems");

            migrationBuilder.DropTable(
                name: "OverrideCostAdjustments");

            migrationBuilder.DropTable(
                name: "PaymentTransactions");

            migrationBuilder.DropTable(
                name: "PlatformCommissions");

            migrationBuilder.DropTable(
                name: "QuotaCounters");

            migrationBuilder.DropTable(
                name: "TenantPaymentGateways");

            migrationBuilder.DropTable(
                name: "TenantPlanFeatures");

            migrationBuilder.DropTable(
                name: "TenantPlanPrices");

            migrationBuilder.DropTable(
                name: "TenantPlanVersions");

            migrationBuilder.DropTable(
                name: "TrialNotifications");

            migrationBuilder.DropTable(
                name: "TRIALSNAPSHOTS");

            migrationBuilder.DropTable(
                name: "CommissionInvoices");

            migrationBuilder.DropTable(
                name: "EditionPrices");

            migrationBuilder.DropTable(
                name: "TenantFeatureOverrides");

            migrationBuilder.DropTable(
                name: "Invoices");

            migrationBuilder.DropTable(
                name: "TenantStripeAccounts");

            migrationBuilder.DropTable(
                name: "UserSubscriptions");

            migrationBuilder.DropTable(
                name: "TenantFeatureDefinitions");

            migrationBuilder.DropTable(
                name: "Features");

            migrationBuilder.DropTable(
                name: "TenantSubscriptions");

            migrationBuilder.DropTable(
                name: "TenantPlanPromotions");

            migrationBuilder.DropTable(
                name: "Editions");

            migrationBuilder.DropTable(
                name: "TenantPlans");

            migrationBuilder.DropTable(
                name: "EditionCategories");
        }
    }
}
