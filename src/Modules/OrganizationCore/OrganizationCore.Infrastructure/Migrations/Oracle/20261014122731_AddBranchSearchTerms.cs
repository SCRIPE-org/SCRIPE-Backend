using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddBranchSearchTerms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BranchSearchTerms",
                columns: table => new
                {
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PROFILE_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TERM = table.Column<string>(type: "VARCHAR2(12)", maxLength: 12, nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BranchSearchTerms", x => new { x.BRANCH_ID, x.PROFILE_VERSION, x.TERM });
                    table.ForeignKey(
                        name: "FK_BranchSearchTerms_BRANCHES_BRANCH_ID",
                        column: x => x.BRANCH_ID,
                        principalTable: "BRANCHES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BranchSearchTerms_TENANT_ID_PROFILE_VERSION_TERM_BRANCH_ID",
                table: "BranchSearchTerms",
                columns: new[] { "TENANT_ID", "PROFILE_VERSION", "TERM", "BRANCH_ID" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BranchSearchTerms");
        }
    }
}
