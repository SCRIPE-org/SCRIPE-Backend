using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.SqlServer
{
    /// <inheritdoc />
    public partial class AddBranchNormalizedSearchName : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "NormalizedSearchName",
                table: "Branches",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SearchProfileVersion",
                table: "Branches",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Branches_TenantId_SearchProfileVersion_NormalizedSearchName",
                table: "Branches",
                columns: new[] { "TenantId", "SearchProfileVersion", "NormalizedSearchName" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Branches_TenantId_SearchProfileVersion_NormalizedSearchName",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "NormalizedSearchName",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "SearchProfileVersion",
                table: "Branches");
        }
    }
}
