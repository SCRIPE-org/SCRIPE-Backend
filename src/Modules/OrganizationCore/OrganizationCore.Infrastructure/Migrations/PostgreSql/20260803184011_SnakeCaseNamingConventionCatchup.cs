using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.PostgreSql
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
                name: "FK_Branches_BusinessUnits_business_unit_id",
                table: "Branches");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessUnits_BusinessUnits_parent_business_unit_id",
                table: "BusinessUnits");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessUnits_LegalEntities_legal_entity_id",
                table: "BusinessUnits");

            migrationBuilder.DropForeignKey(
                name: "FK_Departments_Branches_branch_id",
                table: "Departments");

            migrationBuilder.DropForeignKey(
                name: "FK_Departments_Departments_parent_department_id",
                table: "Departments");

            migrationBuilder.DropForeignKey(
                name: "FK_Sites_Branches_branch_id",
                table: "Sites");

            migrationBuilder.DropForeignKey(
                name: "FK_Teams_Departments_department_id",
                table: "Teams");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Teams",
                table: "Teams");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Sites",
                table: "Sites");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Departments",
                table: "Departments");

            migrationBuilder.DropPrimaryKey(
                name: "PK_Branches",
                table: "Branches");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LegalEntities",
                table: "LegalEntities");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BusinessUnits",
                table: "BusinessUnits");

            migrationBuilder.RenameTable(
                name: "Teams",
                newName: "teams");

            migrationBuilder.RenameTable(
                name: "Sites",
                newName: "sites");

            migrationBuilder.RenameTable(
                name: "Departments",
                newName: "departments");

            migrationBuilder.RenameTable(
                name: "Branches",
                newName: "branches");

            migrationBuilder.RenameTable(
                name: "LegalEntities",
                newName: "legal_entities");

            migrationBuilder.RenameTable(
                name: "BusinessUnits",
                newName: "business_units");

            migrationBuilder.RenameIndex(
                name: "IX_Teams_tenant_id",
                table: "teams",
                newName: "IX_teams_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_Teams_department_id",
                table: "teams",
                newName: "IX_teams_department_id");

            migrationBuilder.RenameIndex(
                name: "IX_Sites_tenant_id",
                table: "sites",
                newName: "IX_sites_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_Sites_branch_id",
                table: "sites",
                newName: "IX_sites_branch_id");

            migrationBuilder.RenameIndex(
                name: "IX_Departments_tenant_id",
                table: "departments",
                newName: "IX_departments_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_Departments_parent_department_id",
                table: "departments",
                newName: "IX_departments_parent_department_id");

            migrationBuilder.RenameIndex(
                name: "IX_Departments_branch_id",
                table: "departments",
                newName: "IX_departments_branch_id");

            migrationBuilder.RenameIndex(
                name: "IX_Branches_tenant_id",
                table: "branches",
                newName: "IX_branches_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_Branches_business_unit_id",
                table: "branches",
                newName: "IX_branches_business_unit_id");

            migrationBuilder.RenameIndex(
                name: "IX_LegalEntities_tenant_id",
                table: "legal_entities",
                newName: "IX_legal_entities_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_BusinessUnits_tenant_id",
                table: "business_units",
                newName: "IX_business_units_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_BusinessUnits_parent_business_unit_id",
                table: "business_units",
                newName: "IX_business_units_parent_business_unit_id");

            migrationBuilder.RenameIndex(
                name: "IX_BusinessUnits_legal_entity_id",
                table: "business_units",
                newName: "IX_business_units_legal_entity_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_teams",
                table: "teams",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_sites",
                table: "sites",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_departments",
                table: "departments",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_branches",
                table: "branches",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_legal_entities",
                table: "legal_entities",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_business_units",
                table: "business_units",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_branches_business_units_business_unit_id",
                table: "branches",
                column: "business_unit_id",
                principalTable: "business_units",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_business_units_business_units_parent_business_unit_id",
                table: "business_units",
                column: "parent_business_unit_id",
                principalTable: "business_units",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_business_units_legal_entities_legal_entity_id",
                table: "business_units",
                column: "legal_entity_id",
                principalTable: "legal_entities",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_departments_branches_branch_id",
                table: "departments",
                column: "branch_id",
                principalTable: "branches",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_departments_departments_parent_department_id",
                table: "departments",
                column: "parent_department_id",
                principalTable: "departments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_sites_branches_branch_id",
                table: "sites",
                column: "branch_id",
                principalTable: "branches",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_teams_departments_department_id",
                table: "teams",
                column: "department_id",
                principalTable: "departments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_branches_business_units_business_unit_id",
                table: "branches");

            migrationBuilder.DropForeignKey(
                name: "FK_business_units_business_units_parent_business_unit_id",
                table: "business_units");

            migrationBuilder.DropForeignKey(
                name: "FK_business_units_legal_entities_legal_entity_id",
                table: "business_units");

            migrationBuilder.DropForeignKey(
                name: "FK_departments_branches_branch_id",
                table: "departments");

            migrationBuilder.DropForeignKey(
                name: "FK_departments_departments_parent_department_id",
                table: "departments");

            migrationBuilder.DropForeignKey(
                name: "FK_sites_branches_branch_id",
                table: "sites");

            migrationBuilder.DropForeignKey(
                name: "FK_teams_departments_department_id",
                table: "teams");

            migrationBuilder.DropPrimaryKey(
                name: "PK_teams",
                table: "teams");

            migrationBuilder.DropPrimaryKey(
                name: "PK_sites",
                table: "sites");

            migrationBuilder.DropPrimaryKey(
                name: "PK_departments",
                table: "departments");

            migrationBuilder.DropPrimaryKey(
                name: "PK_branches",
                table: "branches");

            migrationBuilder.DropPrimaryKey(
                name: "PK_legal_entities",
                table: "legal_entities");

            migrationBuilder.DropPrimaryKey(
                name: "PK_business_units",
                table: "business_units");

            migrationBuilder.RenameTable(
                name: "teams",
                newName: "Teams");

            migrationBuilder.RenameTable(
                name: "sites",
                newName: "Sites");

            migrationBuilder.RenameTable(
                name: "departments",
                newName: "Departments");

            migrationBuilder.RenameTable(
                name: "branches",
                newName: "Branches");

            migrationBuilder.RenameTable(
                name: "legal_entities",
                newName: "LegalEntities");

            migrationBuilder.RenameTable(
                name: "business_units",
                newName: "BusinessUnits");

            migrationBuilder.RenameIndex(
                name: "IX_teams_tenant_id",
                table: "Teams",
                newName: "IX_Teams_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_teams_department_id",
                table: "Teams",
                newName: "IX_Teams_department_id");

            migrationBuilder.RenameIndex(
                name: "IX_sites_tenant_id",
                table: "Sites",
                newName: "IX_Sites_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_sites_branch_id",
                table: "Sites",
                newName: "IX_Sites_branch_id");

            migrationBuilder.RenameIndex(
                name: "IX_departments_tenant_id",
                table: "Departments",
                newName: "IX_Departments_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_departments_parent_department_id",
                table: "Departments",
                newName: "IX_Departments_parent_department_id");

            migrationBuilder.RenameIndex(
                name: "IX_departments_branch_id",
                table: "Departments",
                newName: "IX_Departments_branch_id");

            migrationBuilder.RenameIndex(
                name: "IX_branches_tenant_id",
                table: "Branches",
                newName: "IX_Branches_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_branches_business_unit_id",
                table: "Branches",
                newName: "IX_Branches_business_unit_id");

            migrationBuilder.RenameIndex(
                name: "IX_legal_entities_tenant_id",
                table: "LegalEntities",
                newName: "IX_LegalEntities_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_business_units_tenant_id",
                table: "BusinessUnits",
                newName: "IX_BusinessUnits_tenant_id");

            migrationBuilder.RenameIndex(
                name: "IX_business_units_parent_business_unit_id",
                table: "BusinessUnits",
                newName: "IX_BusinessUnits_parent_business_unit_id");

            migrationBuilder.RenameIndex(
                name: "IX_business_units_legal_entity_id",
                table: "BusinessUnits",
                newName: "IX_BusinessUnits_legal_entity_id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Teams",
                table: "Teams",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Sites",
                table: "Sites",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Departments",
                table: "Departments",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Branches",
                table: "Branches",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LegalEntities",
                table: "LegalEntities",
                column: "id");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BusinessUnits",
                table: "BusinessUnits",
                column: "id");

            migrationBuilder.AddForeignKey(
                name: "FK_Branches_BusinessUnits_business_unit_id",
                table: "Branches",
                column: "business_unit_id",
                principalTable: "BusinessUnits",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessUnits_BusinessUnits_parent_business_unit_id",
                table: "BusinessUnits",
                column: "parent_business_unit_id",
                principalTable: "BusinessUnits",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessUnits_LegalEntities_legal_entity_id",
                table: "BusinessUnits",
                column: "legal_entity_id",
                principalTable: "LegalEntities",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Departments_Branches_branch_id",
                table: "Departments",
                column: "branch_id",
                principalTable: "Branches",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Departments_Departments_parent_department_id",
                table: "Departments",
                column: "parent_department_id",
                principalTable: "Departments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Sites_Branches_branch_id",
                table: "Sites",
                column: "branch_id",
                principalTable: "Branches",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Teams_Departments_department_id",
                table: "Teams",
                column: "department_id",
                principalTable: "Departments",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
