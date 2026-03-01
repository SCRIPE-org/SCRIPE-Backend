using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddTrialNotifications : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TrialNotifications");
        }
    }
}
