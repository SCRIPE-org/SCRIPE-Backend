using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddPlatformLead type.
    /// </summary>
    public partial class AddPlatformLead : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PlatformLeads",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    COMPANYNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    CONTACTNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    EMAIL = table.Column<string>(type: "VARCHAR2(320)", maxLength: 320, nullable: false),
                    PHONE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: true),
                    EDITIONKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    MESSAGE = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    STATUS = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    SOURCE = table.Column<string>(type: "NVARCHAR2(20)", maxLength: 20, nullable: false),
                    REQUESTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    UPDATEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CONVERTEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CONVERTEDTOTENANTID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ASSIGNEDTOADMINID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    ISDELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    ISACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETEDBY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformLeads", x => x.ID);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_EMAIL",
                table: "PlatformLeads",
                column: "EMAIL");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_EMAIL_COMPANYNAME_REQUESTEDAT",
                table: "PlatformLeads",
                columns: new[] { "EMAIL", "COMPANYNAME", "REQUESTEDAT" });

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_REQUESTEDAT",
                table: "PlatformLeads",
                column: "REQUESTEDAT");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformLeads_STATUS",
                table: "PlatformLeads",
                column: "STATUS");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PlatformLeads");
        }
    }
}
