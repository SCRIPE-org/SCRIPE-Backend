using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddLeadActivity type.
    /// </summary>
    public partial class AddLeadActivity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LeadActivities",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEADID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUMMARY = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    NOTE = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 4000, nullable: true),
                    FROMSTATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    TOSTATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    ACTORADMINID = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    ACTORNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    OCCURREDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LeadActivities", x => x.ID);
                    table.ForeignKey(
                        name: "FK_LeadActivities_PlatformLeads_LEADID",
                        column: x => x.LEADID,
                        principalTable: "PlatformLeads",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LeadActivities_LEADID_OCCURREDAT",
                table: "LeadActivities",
                columns: new[] { "LEADID", "OCCURREDAT" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LeadActivities");
        }
    }
}
