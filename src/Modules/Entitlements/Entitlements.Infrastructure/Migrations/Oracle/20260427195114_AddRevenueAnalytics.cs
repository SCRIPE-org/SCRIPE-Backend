using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddRevenueAnalytics : Migration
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnalyticsReportPreferences");

            migrationBuilder.DropTable(
                name: "AnalyticsSnapshots");
        }
    }
}
