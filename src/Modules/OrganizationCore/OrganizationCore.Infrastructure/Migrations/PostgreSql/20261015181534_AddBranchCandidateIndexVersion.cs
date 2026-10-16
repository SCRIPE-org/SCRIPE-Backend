using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddBranchCandidateIndexVersion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "candidate_index_version",
                table: "branches",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_branches_tenant_id_candidate_index_version",
                table: "branches",
                columns: new[] { "tenant_id", "candidate_index_version" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_branches_tenant_id_candidate_index_version",
                table: "branches");

            migrationBuilder.DropColumn(
                name: "candidate_index_version",
                table: "branches");
        }
    }
}
