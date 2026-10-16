using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddBranchCandidateIndexVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CandidateIndexVersion",
                table: "Branches",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Branches_TenantId_CandidateIndexVersion",
                table: "Branches",
                columns: new[] { "TenantId", "CandidateIndexVersion" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Branches_TenantId_CandidateIndexVersion",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "CandidateIndexVersion",
                table: "Branches");
        }
    }
}
