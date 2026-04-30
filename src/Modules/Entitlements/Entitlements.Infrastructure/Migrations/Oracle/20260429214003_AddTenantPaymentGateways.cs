using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTenantPaymentGateways : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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

            migrationBuilder.CreateIndex(
                name: "IX_TenantPaymentGateways_TENANTID_GATEWAY",
                table: "TenantPaymentGateways",
                columns: new[] { "TENANTID", "GATEWAY" },
                unique: true,
                filter: "\"IsDeleted\" = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TenantPaymentGateways");
        }
    }
}
