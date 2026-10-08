using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the SnakeCaseNamingConventionCatchup type.
    /// </summary>
    public partial class SnakeCaseNamingConventionCatchup : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ContactPoints_Parties_party_id",
                table: "ContactPoints");

            migrationBuilder.DropForeignKey(
                name: "FK_MergeCandidates_Parties_duplicate_party_id",
                table: "MergeCandidates");

            migrationBuilder.DropForeignKey(
                name: "FK_MergeCandidates_Parties_primary_party_id",
                table: "MergeCandidates");

            migrationBuilder.DropForeignKey(
                name: "FK_PartyOrganizations_Parties_party_id",
                table: "PartyOrganizations");

            migrationBuilder.DropForeignKey(
                name: "FK_PartyPeople_Parties_party_id",
                table: "PartyPeople");

            migrationBuilder.DropForeignKey(
                name: "FK_PartyRelationships_Parties_source_party_id",
                table: "PartyRelationships");

            migrationBuilder.DropForeignKey(
                name: "FK_PartyRelationships_Parties_target_party_id",
                table: "PartyRelationships");

            migrationBuilder.DropForeignKey(
                name: "FK_PartyRoles_Parties_party_id",
                table: "PartyRoles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Parties",
                table: "Parties");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PartyRoles",
                table: "PartyRoles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PartyRelationships",
                table: "PartyRelationships");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PartyPeople",
                table: "PartyPeople");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PartyOrganizations",
                table: "PartyOrganizations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MergeCandidates",
                table: "MergeCandidates");

            migrationBuilder.DropPrimaryKey(
                name: "PK_ContactPoints",
                table: "ContactPoints");

            migrationBuilder.RenameTable(
                name: "Parties",
                newName: "parties");

            migrationBuilder.RenameTable(
                name: "PartyRoles",
                newName: "party_roles");

            migrationBuilder.RenameTable(
                name: "PartyRelationships",
                newName: "party_relationships");

            migrationBuilder.RenameTable(
                name: "PartyPeople",
                newName: "party_people");

            migrationBuilder.RenameTable(
                name: "PartyOrganizations",
                newName: "party_organizations");

            migrationBuilder.RenameTable(
                name: "MergeCandidates",
                newName: "merge_candidates");

            migrationBuilder.RenameTable(
                name: "ContactPoints",
                newName: "contact_points");

            migrationBuilder.RenameIndex(
                name: "IX_Parties_tenant_id",
                table: "parties",
                newName: "IX_parties_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PartyRoles_tenant_id",
                table: "party_roles",
                newName: "IX_party_roles_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PartyRoles_party_id",
                table: "party_roles",
                newName: "IX_party_roles_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_PartyRelationships_tenant_id",
                table: "party_relationships",
                newName: "IX_party_relationships_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PartyRelationships_target_party_id",
                table: "party_relationships",
                newName: "IX_party_relationships_target_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_PartyRelationships_source_party_id",
                table: "party_relationships",
                newName: "IX_party_relationships_source_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_PartyPeople_tenant_id",
                table: "party_people",
                newName: "IX_party_people_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PartyPeople_party_id",
                table: "party_people",
                newName: "IX_party_people_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_PartyOrganizations_tenant_id",
                table: "party_organizations",
                newName: "IX_party_organizations_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_PartyOrganizations_party_id",
                table: "party_organizations",
                newName: "IX_party_organizations_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_MergeCandidates_tenant_id",
                table: "merge_candidates",
                newName: "IX_merge_candidates_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_MergeCandidates_primary_party_id",
                table: "merge_candidates",
                newName: "IX_merge_candidates_primary_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_MergeCandidates_duplicate_party_id",
                table: "merge_candidates",
                newName: "IX_merge_candidates_duplicate_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_ContactPoints_tenant_id",
                table: "contact_points",
                newName: "IX_contact_points_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_ContactPoints_party_id",
                table: "contact_points",
                newName: "IX_contact_points_party_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_parties",
                table: "parties",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_party_roles",
                table: "party_roles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_party_relationships",
                table: "party_relationships",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_party_people",
                table: "party_people",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_party_organizations",
                table: "party_organizations",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_merge_candidates",
                table: "merge_candidates",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_contact_points",
                table: "contact_points",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_contact_points_parties_party_id",
                table: "contact_points",
                column: "party_id",
                principalTable: "parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_merge_candidates_parties_duplicate_party_id",
                table: "merge_candidates",
                column: "duplicate_party_id",
                principalTable: "parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_merge_candidates_parties_primary_party_id",
                table: "merge_candidates",
                column: "primary_party_id",
                principalTable: "parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_party_organizations_parties_party_id",
                table: "party_organizations",
                column: "party_id",
                principalTable: "parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_party_people_parties_party_id",
                table: "party_people",
                column: "party_id",
                principalTable: "parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_party_relationships_parties_source_party_id",
                table: "party_relationships",
                column: "source_party_id",
                principalTable: "parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_party_relationships_parties_target_party_id",
                table: "party_relationships",
                column: "target_party_id",
                principalTable: "parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_party_roles_parties_party_id",
                table: "party_roles",
                column: "party_id",
                principalTable: "parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_contact_points_parties_party_id",
                table: "contact_points");

            migrationBuilder.DropForeignKey(
                name: "FK_merge_candidates_parties_duplicate_party_id",
                table: "merge_candidates");

            migrationBuilder.DropForeignKey(
                name: "FK_merge_candidates_parties_primary_party_id",
                table: "merge_candidates");

            migrationBuilder.DropForeignKey(
                name: "FK_party_organizations_parties_party_id",
                table: "party_organizations");

            migrationBuilder.DropForeignKey(
                name: "FK_party_people_parties_party_id",
                table: "party_people");

            migrationBuilder.DropForeignKey(
                name: "FK_party_relationships_parties_source_party_id",
                table: "party_relationships");

            migrationBuilder.DropForeignKey(
                name: "FK_party_relationships_parties_target_party_id",
                table: "party_relationships");

            migrationBuilder.DropForeignKey(
                name: "FK_party_roles_parties_party_id",
                table: "party_roles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_parties",
                table: "parties");

            migrationBuilder.DropPrimaryKey(
                name: "PK_party_roles",
                table: "party_roles");

            migrationBuilder.DropPrimaryKey(
                name: "PK_party_relationships",
                table: "party_relationships");

            migrationBuilder.DropPrimaryKey(
                name: "PK_party_people",
                table: "party_people");

            migrationBuilder.DropPrimaryKey(
                name: "PK_party_organizations",
                table: "party_organizations");

            migrationBuilder.DropPrimaryKey(
                name: "PK_merge_candidates",
                table: "merge_candidates");

            migrationBuilder.DropPrimaryKey(
                name: "PK_contact_points",
                table: "contact_points");

            migrationBuilder.RenameTable(
                name: "parties",
                newName: "Parties");

            migrationBuilder.RenameTable(
                name: "party_roles",
                newName: "PartyRoles");

            migrationBuilder.RenameTable(
                name: "party_relationships",
                newName: "PartyRelationships");

            migrationBuilder.RenameTable(
                name: "party_people",
                newName: "PartyPeople");

            migrationBuilder.RenameTable(
                name: "party_organizations",
                newName: "PartyOrganizations");

            migrationBuilder.RenameTable(
                name: "merge_candidates",
                newName: "MergeCandidates");

            migrationBuilder.RenameTable(
                name: "contact_points",
                newName: "ContactPoints");

            migrationBuilder.RenameIndex(
                name: "IX_parties_tenant_id",
                table: "Parties",
                newName: "IX_Parties_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_party_roles_tenant_id",
                table: "PartyRoles",
                newName: "IX_PartyRoles_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_party_roles_party_id",
                table: "PartyRoles",
                newName: "IX_PartyRoles_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_party_relationships_tenant_id",
                table: "PartyRelationships",
                newName: "IX_PartyRelationships_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_party_relationships_target_party_id",
                table: "PartyRelationships",
                newName: "IX_PartyRelationships_target_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_party_relationships_source_party_id",
                table: "PartyRelationships",
                newName: "IX_PartyRelationships_source_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_party_people_tenant_id",
                table: "PartyPeople",
                newName: "IX_PartyPeople_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_party_people_party_id",
                table: "PartyPeople",
                newName: "IX_PartyPeople_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_party_organizations_tenant_id",
                table: "PartyOrganizations",
                newName: "IX_PartyOrganizations_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_party_organizations_party_id",
                table: "PartyOrganizations",
                newName: "IX_PartyOrganizations_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_merge_candidates_tenant_id",
                table: "MergeCandidates",
                newName: "IX_MergeCandidates_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_merge_candidates_primary_party_id",
                table: "MergeCandidates",
                newName: "IX_MergeCandidates_primary_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_merge_candidates_duplicate_party_id",
                table: "MergeCandidates",
                newName: "IX_MergeCandidates_duplicate_party_id");

            migrationBuilder.RenameIndex(
                name: "IX_contact_points_tenant_id",
                table: "ContactPoints",
                newName: "IX_ContactPoints_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_contact_points_party_id",
                table: "ContactPoints",
                newName: "IX_ContactPoints_party_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Parties",
                table: "Parties",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PartyRoles",
                table: "PartyRoles",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PartyRelationships",
                table: "PartyRelationships",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PartyPeople",
                table: "PartyPeople",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PartyOrganizations",
                table: "PartyOrganizations",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MergeCandidates",
                table: "MergeCandidates",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ContactPoints",
                table: "ContactPoints",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_ContactPoints_Parties_party_id",
                table: "ContactPoints",
                column: "party_id",
                principalTable: "Parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MergeCandidates_Parties_duplicate_party_id",
                table: "MergeCandidates",
                column: "duplicate_party_id",
                principalTable: "Parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MergeCandidates_Parties_primary_party_id",
                table: "MergeCandidates",
                column: "primary_party_id",
                principalTable: "Parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PartyOrganizations_Parties_party_id",
                table: "PartyOrganizations",
                column: "party_id",
                principalTable: "Parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PartyPeople_Parties_party_id",
                table: "PartyPeople",
                column: "party_id",
                principalTable: "Parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PartyRelationships_Parties_source_party_id",
                table: "PartyRelationships",
                column: "source_party_id",
                principalTable: "Parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PartyRelationships_Parties_target_party_id",
                table: "PartyRelationships",
                column: "target_party_id",
                principalTable: "Parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PartyRoles_Parties_party_id",
                table: "PartyRoles",
                column: "party_id",
                principalTable: "Parties",
                principalColumn: "id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
