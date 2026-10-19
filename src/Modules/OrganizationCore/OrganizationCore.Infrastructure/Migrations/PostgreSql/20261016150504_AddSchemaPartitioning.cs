using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchemaPartitioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "organizationcore");

            migrationBuilder.RenameTable(
                name: "teams",
                newName: "teams",
                newSchema: "organizationcore");

            migrationBuilder.RenameTable(
                name: "sites",
                newName: "sites",
                newSchema: "organizationcore");

            migrationBuilder.RenameTable(
                name: "legal_entities",
                newName: "legal_entities",
                newSchema: "organizationcore");

            migrationBuilder.RenameTable(
                name: "departments",
                newName: "departments",
                newSchema: "organizationcore");

            migrationBuilder.RenameTable(
                name: "business_units",
                newName: "business_units",
                newSchema: "organizationcore");

            migrationBuilder.RenameTable(
                name: "BranchSearchTerms",
                newName: "BranchSearchTerms",
                newSchema: "organizationcore");

            migrationBuilder.RenameTable(
                name: "branches",
                newName: "branches",
                newSchema: "organizationcore");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "teams",
                schema: "organizationcore",
                newName: "teams");

            migrationBuilder.RenameTable(
                name: "sites",
                schema: "organizationcore",
                newName: "sites");

            migrationBuilder.RenameTable(
                name: "legal_entities",
                schema: "organizationcore",
                newName: "legal_entities");

            migrationBuilder.RenameTable(
                name: "departments",
                schema: "organizationcore",
                newName: "departments");

            migrationBuilder.RenameTable(
                name: "business_units",
                schema: "organizationcore",
                newName: "business_units");

            migrationBuilder.RenameTable(
                name: "BranchSearchTerms",
                schema: "organizationcore",
                newName: "BranchSearchTerms");

            migrationBuilder.RenameTable(
                name: "branches",
                schema: "organizationcore",
                newName: "branches");
        }
    }
}
