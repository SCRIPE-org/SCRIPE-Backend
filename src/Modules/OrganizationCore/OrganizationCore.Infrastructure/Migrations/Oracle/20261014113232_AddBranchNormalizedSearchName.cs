using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddBranchNormalizedSearchName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NORMALIZED_SEARCH_NAME",
                table: "BRANCHES",
                type: "VARCHAR2(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SEARCH_PROFILE_VERSION",
                table: "BRANCHES",
                type: "NUMBER(10)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_BRANCHES_TENANT_ID_SEARCH_PROFILE_VERSION_NORMALIZED_SEARCH_NAME",
                table: "BRANCHES",
                columns: new[] { "TENANT_ID", "SEARCH_PROFILE_VERSION", "NORMALIZED_SEARCH_NAME" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_BRANCHES_TENANT_ID_SEARCH_PROFILE_VERSION_NORMALIZED_SEARCH_NAME",
                table: "BRANCHES");

            migrationBuilder.DropColumn(
                name: "NORMALIZED_SEARCH_NAME",
                table: "BRANCHES");

            migrationBuilder.DropColumn(
                name: "SEARCH_PROFILE_VERSION",
                table: "BRANCHES");
        }
    }
}
