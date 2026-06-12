using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddSignupSession : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SIGNUPSESSIONS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REF = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SUBSCRIPTIONID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EMAIL = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: false),
                    EDITIONID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BILLINGCYCLE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CURRENCY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DEFAULTLOCALE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ACTIVECHECKOUTSESSIONID = table.Column<string>(type: "VARCHAR2(255)", maxLength: 255, nullable: true),
                    USEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRESAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false, defaultValueSql: "GETUTCDATE()"),
                    ROWVERSION = table.Column<byte[]>(type: "RAW(8)", rowVersion: true, nullable: false),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SIGNUPSESSIONS", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUPSESSIONS_ACTIVECHECKOUTSESSIONID",
                table: "SIGNUPSESSIONS",
                column: "ACTIVECHECKOUTSESSIONID");

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUPSESSIONS_REF",
                table: "SIGNUPSESSIONS",
                column: "REF",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUPSESSIONS_STATUS_EXPIRESAT",
                table: "SIGNUPSESSIONS",
                columns: new[] { "STATUS", "EXPIRESAT" });

            migrationBuilder.CreateIndex(
                name: "IX_SIGNUPSESSIONS_TENANTID",
                table: "SIGNUPSESSIONS",
                column: "TENANTID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SIGNUPSESSIONS");
        }
    }
}
