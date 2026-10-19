using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddBranchNormalizedSearchName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "normalized_search_name",
                table: "branches",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "search_profile_version",
                table: "branches",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_branches_tenant_id_search_profile_version_normalized_search~",
                table: "branches",
                columns: new[] { "tenant_id", "search_profile_version", "normalized_search_name" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_branches_tenant_id_search_profile_version_normalized_search~",
                table: "branches");

            migrationBuilder.DropColumn(
                name: "normalized_search_name",
                table: "branches");

            migrationBuilder.DropColumn(
                name: "search_profile_version",
                table: "branches");
        }
    }
}
