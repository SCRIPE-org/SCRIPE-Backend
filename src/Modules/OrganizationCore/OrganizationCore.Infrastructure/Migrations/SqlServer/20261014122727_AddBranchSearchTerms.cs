using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.SqlServer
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
                    BranchId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProfileVersion = table.Column<int>(type: "int", nullable: false),
                    Term = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BranchSearchTerms", x => new { x.BranchId, x.ProfileVersion, x.Term });
                    table.ForeignKey(
                        name: "FK_BranchSearchTerms_Branches_BranchId",
                        column: x => x.BranchId,
                        principalTable: "Branches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BranchSearchTerms_TenantId_ProfileVersion_Term_BranchId",
                table: "BranchSearchTerms",
                columns: new[] { "TenantId", "ProfileVersion", "Term", "BranchId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BranchSearchTerms");
        }
    }
}
