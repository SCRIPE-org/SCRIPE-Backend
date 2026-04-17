using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTierTwoSubscriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TenantPlans",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
                    PRICE = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    CURRENCY = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    BILLINGCYCLE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISPUBLIC = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    TRIALDAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MAXUSERS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                name: "TenantPlanFeatures",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTPLANID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    VALUE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    VALUETYPE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    DISPLAYNAME = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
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
                    STATUS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    STARTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CANCELLEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    TRIALENDSAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    ISAUTORENEW = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    EXTERNALREF = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(1000)", maxLength: 1000, nullable: true),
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
                        name: "FK_UserSubscriptions_TenantPlans_TENANTPLANID",
                        column: x => x.TENANTPLANID,
                        principalTable: "TenantPlans",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TENANTPLANID",
                table: "TenantPlanFeatures",
                column: "TENANTPLANID");

            migrationBuilder.CreateIndex(
                name: "IX_TenantPlanFeatures_TENANTPLANID_KEY",
                table: "TenantPlanFeatures",
                columns: new[] { "TENANTPLANID", "KEY" },
                unique: true);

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
                name: "IX_UserSubscriptions_EXPIRESAT",
                table: "UserSubscriptions",
                column: "EXPIRESAT");

            migrationBuilder.CreateIndex(
                name: "IX_UserSubscriptions_ISDELETED",
                table: "UserSubscriptions",
                column: "ISDELETED");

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
                name: "TenantPlanFeatures");

            migrationBuilder.DropTable(
                name: "UserSubscriptions");

            migrationBuilder.DropTable(
                name: "TenantPlans");
        }
    }
}
