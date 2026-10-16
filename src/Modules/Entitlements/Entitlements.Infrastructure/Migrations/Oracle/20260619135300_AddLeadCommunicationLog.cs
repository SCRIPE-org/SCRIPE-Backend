using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddLeadCommunicationLog type.
    /// </summary>
    public partial class AddLeadCommunicationLog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LeadCommunicationLogs",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEADID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SUBJECT = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    BODYHTML = table.Column<string>(type: "CLOB", nullable: false),
                    BODYTEXT = table.Column<string>(type: "VARCHAR2(4000)", maxLength: 8000, nullable: false),
                    SENTBYADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SENTBYADMINNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    RECIPIENTEMAIL = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    RECIPIENTNAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    SENTAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERRORMESSAGE = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    TEMPLATEKEY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    SENDERROLE = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_LeadCommunicationLogs", x => x.ID);
                    table.ForeignKey(
                        name: "FK_LeadCommunicationLogs_PlatformLeads_LEADID",
                        column: x => x.LEADID,
                        principalTable: "PlatformLeads",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LeadCommunicationLogs_LEADID",
                table: "LeadCommunicationLogs",
                column: "LEADID");

            migrationBuilder.CreateIndex(
                name: "IX_LeadCommunicationLogs_SENTAT",
                table: "LeadCommunicationLogs",
                column: "SENTAT");

            migrationBuilder.CreateIndex(
                name: "IX_LeadCommunicationLogs_SENTBYADMINID",
                table: "LeadCommunicationLogs",
                column: "SENTBYADMINID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LeadCommunicationLogs");
        }
    }
}
