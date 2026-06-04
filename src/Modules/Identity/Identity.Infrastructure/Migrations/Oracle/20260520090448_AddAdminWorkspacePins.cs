using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddAdminWorkspacePins : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ADMINWORKSPACEPINS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADMINID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    WORKSPACEID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SORTORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PINNEDAT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ADMINWORKSPACEPINS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ADMINWORKSPACEPINS_ADMINS_ADMINID",
                        column: x => x.ADMINID,
                        principalTable: "ADMINS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ADMINWORKSPACEPINS_WORKSPACES_WORKSPACEID",
                        column: x => x.WORKSPACEID,
                        principalTable: "WORKSPACES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID",
                table: "ADMINWORKSPACEPINS",
                column: "ADMINID");

            migrationBuilder.CreateIndex(
                name: "IX_ADMINWORKSPACEPINS_ADMINID_WORKSPACEID",
                table: "ADMINWORKSPACEPINS",
                columns: new[] { "ADMINID", "WORKSPACEID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ADMINWORKSPACEPINS_WORKSPACEID",
                table: "ADMINWORKSPACEPINS",
                column: "WORKSPACEID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ADMINWORKSPACEPINS");
        }
    }
}
