using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddBranchCandidateIndexVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CANDIDATE_INDEX_VERSION",
                table: "BRANCHES",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BRANCHES_TENANT_ID_CANDIDATE_INDEX_VERSION",
                table: "BRANCHES",
                columns: new[] { "TENANT_ID", "CANDIDATE_INDEX_VERSION" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BRANCHES_TENANT_ID_CANDIDATE_INDEX_VERSION",
                table: "BRANCHES");

            migrationBuilder.DropColumn(
                name: "CANDIDATE_INDEX_VERSION",
                table: "BRANCHES");
        }
    }
}
