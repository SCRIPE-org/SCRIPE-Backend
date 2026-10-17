using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddSchemaPartitioning : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "partykernel");

            migrationBuilder.RenameTable(
                name: "party_tenant_usages",
                newName: "party_tenant_usages",
                newSchema: "partykernel");

            migrationBuilder.RenameTable(
                name: "party_roles",
                newName: "party_roles",
                newSchema: "partykernel");

            migrationBuilder.RenameTable(
                name: "party_relationships",
                newName: "party_relationships",
                newSchema: "partykernel");

            migrationBuilder.RenameTable(
                name: "party_person_create_receipts",
                newName: "party_person_create_receipts",
                newSchema: "partykernel");

            migrationBuilder.RenameTable(
                name: "party_people",
                newName: "party_people",
                newSchema: "partykernel");

            migrationBuilder.RenameTable(
                name: "party_organizations",
                newName: "party_organizations",
                newSchema: "partykernel");

            migrationBuilder.RenameTable(
                name: "party_organization_create_receipts",
                newName: "party_organization_create_receipts",
                newSchema: "partykernel");

            migrationBuilder.RenameTable(
                name: "parties",
                newName: "parties",
                newSchema: "partykernel");

            migrationBuilder.RenameTable(
                name: "merge_candidates",
                newName: "merge_candidates",
                newSchema: "partykernel");

            migrationBuilder.RenameTable(
                name: "contact_points",
                newName: "contact_points",
                newSchema: "partykernel");

            migrationBuilder.RenameTable(
                name: "contact_point_create_receipts",
                newName: "contact_point_create_receipts",
                newSchema: "partykernel");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(
                name: "party_tenant_usages",
                schema: "partykernel",
                newName: "party_tenant_usages");

            migrationBuilder.RenameTable(
                name: "party_roles",
                schema: "partykernel",
                newName: "party_roles");

            migrationBuilder.RenameTable(
                name: "party_relationships",
                schema: "partykernel",
                newName: "party_relationships");

            migrationBuilder.RenameTable(
                name: "party_person_create_receipts",
                schema: "partykernel",
                newName: "party_person_create_receipts");

            migrationBuilder.RenameTable(
                name: "party_people",
                schema: "partykernel",
                newName: "party_people");

            migrationBuilder.RenameTable(
                name: "party_organizations",
                schema: "partykernel",
                newName: "party_organizations");

            migrationBuilder.RenameTable(
                name: "party_organization_create_receipts",
                schema: "partykernel",
                newName: "party_organization_create_receipts");

            migrationBuilder.RenameTable(
                name: "parties",
                schema: "partykernel",
                newName: "parties");

            migrationBuilder.RenameTable(
                name: "merge_candidates",
                schema: "partykernel",
                newName: "merge_candidates");

            migrationBuilder.RenameTable(
                name: "contact_points",
                schema: "partykernel",
                newName: "contact_points");

            migrationBuilder.RenameTable(
                name: "contact_point_create_receipts",
                schema: "partykernel",
                newName: "contact_point_create_receipts");
        }
    }
}
