using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class UpdateTheEntitlements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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

            migrationBuilder.CreateIndex(
                name: "IX_TRIALSNAPSHOTS_SUBSCRIPTIONID",
                table: "TRIALSNAPSHOTS",
                column: "SUBSCRIPTIONID",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TRIALSNAPSHOTS");
        }
    }
}
