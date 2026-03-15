using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTenantDomains : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TENANTS_DOMAINNAME",
                table: "TENANTS");

            migrationBuilder.DropColumn(
                name: "DOMAINNAME",
                table: "TENANTS");

            migrationBuilder.CreateTable(
                name: "TENANTDOMAINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANTID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DOMAIN = table.Column<string>(type: "VARCHAR2(253)", maxLength: 253, nullable: false),
                    TYPE = table.Column<string>(type: "VARCHAR2(10)", maxLength: 10, nullable: false),
                    ISPRIMARY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISVERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    VERIFICATIONTOKEN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    VERIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CREATEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    MODIFIEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TENANTDOMAINS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TENANTDOMAINS_TENANTS_TENANTID",
                        column: x => x.TENANTID,
                        principalTable: "TENANTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TENANTDOMAINS_DOMAIN",
                table: "TENANTDOMAINS",
                column: "DOMAIN",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANTDOMAINS_TENANTID",
                table: "TENANTDOMAINS",
                column: "TENANTID");

            migrationBuilder.CreateIndex(
                name: "IX_TENANTDOMAINS_TENANTID_ISPRIMARY",
                table: "TENANTDOMAINS",
                columns: new[] { "TENANTID", "ISPRIMARY" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TENANTDOMAINS");

            migrationBuilder.AddColumn<string>(
                name: "DOMAINNAME",
                table: "TENANTS",
                type: "VARCHAR2(253)",
                maxLength: 253,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TENANTS_DOMAINNAME",
                table: "TENANTS",
                column: "DOMAINNAME",
                unique: true,
                filter: "[DomainName] IS NOT NULL");
        }
    }
}
