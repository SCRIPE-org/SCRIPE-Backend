using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Analytics.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddAnalyticsEventFoundation type.
    /// </summary>
    public partial class AddAnalyticsEventFoundation : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AnalyticsDailyMetrics",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EVENTNAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    BUCKETDATEUTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COUNT = table.Column<long>(type: "NUMBER(19)", nullable: false),
                    VALUESUM = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    VALUEMIN = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: true),
                    VALUEMAX = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: true),
                    LASTEVENTAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_AnalyticsDailyMetrics", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "AnalyticsEvents",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EVENTNAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: false),
                    SCHEMAVERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SOURCEMODULE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    SUBJECTENTITYTYPEKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    SUBJECTENTITYID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACTORID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CORRELATIONID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    VALUE = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: true),
                    UNIT = table.Column<string>(type: "VARCHAR2(32)", maxLength: 32, nullable: true),
                    PAYLOADJSON = table.Column<string>(type: "CLOB", nullable: true),
                    OCCURREDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IDEMPOTENCYKEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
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
                    table.PrimaryKey("PK_AnalyticsEvents", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsDailyMetrics_TENANTID",
                table: "AnalyticsDailyMetrics",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsDailyMetrics_TENANTID_EVENTNAME_BUCKETDATEUTC",
                table: "AnalyticsDailyMetrics",
                columns: new[] { "TENANTID", "EVENTNAME", "BUCKETDATEUTC" },
                unique: true,
                filter: "\"TENANTID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsEvents_SUBJECTENTITYTYPEKEY_SUBJECTENTITYID",
                table: "AnalyticsEvents",
                columns: new[] { "SUBJECTENTITYTYPEKEY", "SUBJECTENTITYID" });

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsEvents_TENANTID",
                table: "AnalyticsEvents",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsEvents_TENANTID_EVENTNAME_OCCURREDAT",
                table: "AnalyticsEvents",
                columns: new[] { "TENANTID", "EVENTNAME", "OCCURREDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsEvents_TENANTID_IDEMPOTENCYKEY",
                table: "AnalyticsEvents",
                columns: new[] { "TENANTID", "IDEMPOTENCYKEY" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnalyticsDailyMetrics");

            migrationBuilder.DropTable(
                name: "AnalyticsEvents");
        }
    }
}
