using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Editions",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DISPLAYNAMEEN = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    DISPLAYNAMEAR = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISRETIRED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TIERLEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CREATEDBYTENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FALLBACKEDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OVERFLOWPOLICY = table.Column<string>(type: "NVARCHAR2(50)", maxLength: 50, nullable: false, defaultValue: "Block"),
                    ALLOWMONTHLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOWYEARLY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOWLIFETIME = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ALLOWTRIAL = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TRIALDURATIONDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRIALISFREE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TRIALDISCOUNTPERCENT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    GRACEPERIODDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                        name: "FK_Editions_Editions_FALLBACKEDITIONID",
                        column: x => x.FALLBACKEDITIONID,
                        principalTable: "Editions",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.SetNull);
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
                    PROMOTIONEXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REFUNDTYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REFUNDAMOUNT = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    REFUNDEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REFUNDREASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    STRIPECUSTOMERID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    STRIPESUBSCRIPTIONID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    STRIPEPAYMENTINTENTID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    STRIPEINVOICEID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    STRIPEPRODUCTID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    STRIPEPRICEID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    DUNNINGATTEMPT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LASTPAYMENTATTEMPTAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    NEXTRETRYAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LASTPAYMENTFAILUREREASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CURRENTPERIODSTART = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CURRENTPERIODEND = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                name: "EditionFeatures",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    EDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FEATUREID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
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
                filter: "[PromoCode] IS NOT NULL AND [IsDeleted] = 0");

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
                name: "IX_OverrideCostAdjustments_ISDELETED",
                table: "OverrideCostAdjustments",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_OverrideCostAdjustments_OVERRIDEID",
                table: "OverrideCostAdjustments",
                column: "OVERRIDEID",
                unique: true,
                filter: "[IsDeleted] = 0");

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
                unique: true,
                filter: "[IsDeleted] = 0");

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
                name: "IX_TenantSubscriptions_DOWNGRADEDFROMEDITIONID",
                table: "TenantSubscriptions",
                column: "DOWNGRADEDFROMEDITIONID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantSubscriptions_EDITIONID",
                table: "TenantSubscriptions",
                column: "EDITIONID");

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
                name: "EditionFeatures");

            migrationBuilder.DropTable(
                name: "EditionPrices");

            migrationBuilder.DropTable(
                name: "EditionPromotions");

            migrationBuilder.DropTable(
                name: "EditionVersions");

            migrationBuilder.DropTable(
                name: "InvoiceLineItems");

            migrationBuilder.DropTable(
                name: "ModuleFeatureDefinitions");

            migrationBuilder.DropTable(
                name: "OverrideCostAdjustments");

            migrationBuilder.DropTable(
                name: "PlatformRevenueRecords");

            migrationBuilder.DropTable(
                name: "ProcessedWebhookEvents");

            migrationBuilder.DropTable(
                name: "QuotaCounters");

            migrationBuilder.DropTable(
                name: "TenantPaymentConfigurations");

            migrationBuilder.DropTable(
                name: "TenantPlanFeatures");

            migrationBuilder.DropTable(
                name: "TrialNotifications");

            migrationBuilder.DropTable(
                name: "TRIALSNAPSHOTS");

            migrationBuilder.DropTable(
                name: "UsageRecords");

            migrationBuilder.DropTable(
                name: "UserPlanOverrides");

            migrationBuilder.DropTable(
                name: "UserSubscriptions");

            migrationBuilder.DropTable(
                name: "Invoices");

            migrationBuilder.DropTable(
                name: "TenantFeatureOverrides");

            migrationBuilder.DropTable(
                name: "TenantPlans");

            migrationBuilder.DropTable(
                name: "TenantSubscriptions");

            migrationBuilder.DropTable(
                name: "Features");

            migrationBuilder.DropTable(
                name: "Editions");
        }
    }
}
