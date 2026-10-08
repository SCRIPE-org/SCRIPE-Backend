using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddSignupWelcomeContent type.
    /// </summary>
    public partial class AddSignupWelcomeContent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SignupCustomerLogos",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    ASSETURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISREALDATA = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_SignupCustomerLogos", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "SignupTrustMarks",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    KIND = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    LABELEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LABELAR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    ICONKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    ASSETURL = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ISSYSTEM = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISREALDATA = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_SignupTrustMarks", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "SignupWelcomeContents",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    HEADLINEEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    HEADLINEAR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    SUBCOPYEN = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    SUBCOPYAR = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    CTALABELEN = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    CTALABELAR = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: false),
                    TRUSTEDBYCOUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRUSTEDBYLABELEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    TRUSTEDBYLABELAR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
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
                    table.PrimaryKey("PK_SignupWelcomeContents", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SignupCustomerLogos_ISDELETED",
                table: "SignupCustomerLogos",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_SignupCustomerLogos_KEY",
                table: "SignupCustomerLogos",
                column: "KEY",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SignupCustomerLogos_SORTORDER",
                table: "SignupCustomerLogos",
                column: "SORTORDER");

            migrationBuilder.CreateIndex(
                name: "IX_SignupTrustMarks_ISDELETED",
                table: "SignupTrustMarks",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_SignupTrustMarks_KEY",
                table: "SignupTrustMarks",
                column: "KEY",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SignupTrustMarks_SORTORDER",
                table: "SignupTrustMarks",
                column: "SORTORDER");

            migrationBuilder.CreateIndex(
                name: "IX_SignupWelcomeContents_ISDELETED",
                table: "SignupWelcomeContents",
                column: "ISDELETED");

            migrationBuilder.CreateIndex(
                name: "IX_SignupWelcomeContents_KEY",
                table: "SignupWelcomeContents",
                column: "KEY",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SignupCustomerLogos");

            migrationBuilder.DropTable(
                name: "SignupTrustMarks");

            migrationBuilder.DropTable(
                name: "SignupWelcomeContents");
        }
    }
}
