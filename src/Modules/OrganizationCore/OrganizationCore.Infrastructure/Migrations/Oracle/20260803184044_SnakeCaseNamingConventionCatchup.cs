using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.Oracle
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
                name: "FK_Branches_BusinessUnits_BUSINESSUNITID",
                table: "Branches");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessUnits_BusinessUnits_PARENTBUSINESSUNITID",
                table: "BusinessUnits");

            migrationBuilder.DropForeignKey(
                name: "FK_BusinessUnits_LegalEntities_LEGALENTITYID",
                table: "BusinessUnits");

            migrationBuilder.DropForeignKey(
                name: "FK_Departments_Branches_BRANCHID",
                table: "Departments");

            migrationBuilder.DropForeignKey(
                name: "FK_Departments_Departments_PARENTDEPARTMENTID",
                table: "Departments");

            migrationBuilder.DropForeignKey(
                name: "FK_Sites_Branches_BRANCHID",
                table: "Sites");

            migrationBuilder.DropForeignKey(
                name: "FK_Teams_Departments_DEPARTMENTID",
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
                newName: "TEAMS");

            migrationBuilder.RenameTable(
                name: "Sites",
                newName: "SITES");

            migrationBuilder.RenameTable(
                name: "Departments",
                newName: "DEPARTMENTS");

            migrationBuilder.RenameTable(
                name: "Branches",
                newName: "BRANCHES");

            migrationBuilder.RenameTable(
                name: "LegalEntities",
                newName: "LEGAL_ENTITIES");

            migrationBuilder.RenameTable(
                name: "BusinessUnits",
                newName: "BUSINESS_UNITS");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "TEAMS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "TEAMS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "TEAMS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "TEAMS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "TEAMS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DEPARTMENTID",
                table: "TEAMS",
                newName: "DEPARTMENT_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "TEAMS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "TEAMS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "TEAMS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "TEAMS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_Teams_TENANTID",
                table: "TEAMS",
                newName: "IX_TEAMS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Teams_DEPARTMENTID",
                table: "TEAMS",
                newName: "IX_TEAMS_DEPARTMENT_ID");

            migrationBuilder.RenameColumn(
                name: "TIMEZONE",
                table: "SITES",
                newName: "TIME_ZONE");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "SITES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "SITES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "SITES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "SITES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "SITES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "SITES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "SITES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "SITES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "SITES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BRANCHID",
                table: "SITES",
                newName: "BRANCH_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Sites_TENANTID",
                table: "SITES",
                newName: "IX_SITES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Sites_BRANCHID",
                table: "SITES",
                newName: "IX_SITES_BRANCH_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "DEPARTMENTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PARENTDEPARTMENTID",
                table: "DEPARTMENTS",
                newName: "PARENT_DEPARTMENT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "DEPARTMENTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "DEPARTMENTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "DEPARTMENTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "DEPARTMENTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "DEPARTMENTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "DEPARTMENTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "DEPARTMENTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "DEPARTMENTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BRANCHID",
                table: "DEPARTMENTS",
                newName: "BRANCH_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Departments_TENANTID",
                table: "DEPARTMENTS",
                newName: "IX_DEPARTMENTS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Departments_PARENTDEPARTMENTID",
                table: "DEPARTMENTS",
                newName: "IX_DEPARTMENTS_PARENT_DEPARTMENT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Departments_BRANCHID",
                table: "DEPARTMENTS",
                newName: "IX_DEPARTMENTS_BRANCH_ID");

            migrationBuilder.RenameColumn(
                name: "TIMEZONE",
                table: "BRANCHES",
                newName: "TIME_ZONE");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "BRANCHES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "BRANCHES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "BRANCHES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "BRANCHES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "BRANCHES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "BRANCHES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "BRANCHES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "BRANCHES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "BRANCHES",
                newName: "CREATED_AT");

            migrationBuilder.RenameColumn(
                name: "BUSINESSUNITID",
                table: "BRANCHES",
                newName: "BUSINESS_UNIT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Branches_TENANTID",
                table: "BRANCHES",
                newName: "IX_BRANCHES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_Branches_BUSINESSUNITID",
                table: "BRANCHES",
                newName: "IX_BRANCHES_BUSINESS_UNIT_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "LEGAL_ENTITIES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "REGISTRATIONNUMBER",
                table: "LEGAL_ENTITIES",
                newName: "REGISTRATION_NUMBER");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "LEGAL_ENTITIES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "LEGAL_ENTITIES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "LEGAL_ENTITIES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "LEGAL_ENTITIES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "LEGAL_ENTITIES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "LEGAL_ENTITIES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DEFAULTTIMEZONE",
                table: "LEGAL_ENTITIES",
                newName: "DEFAULT_TIME_ZONE");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "LEGAL_ENTITIES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "LEGAL_ENTITIES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_LegalEntities_TENANTID",
                table: "LEGAL_ENTITIES",
                newName: "IX_LEGAL_ENTITIES_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "BUSINESS_UNITS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PARENTBUSINESSUNITID",
                table: "BUSINESS_UNITS",
                newName: "PARENT_BUSINESS_UNIT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "BUSINESS_UNITS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "BUSINESS_UNITS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LEGALENTITYID",
                table: "BUSINESS_UNITS",
                newName: "LEGAL_ENTITY_ID");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "BUSINESS_UNITS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "BUSINESS_UNITS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "BUSINESS_UNITS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "BUSINESS_UNITS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "BUSINESS_UNITS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "BUSINESS_UNITS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_BusinessUnits_TENANTID",
                table: "BUSINESS_UNITS",
                newName: "IX_BUSINESS_UNITS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BusinessUnits_PARENTBUSINESSUNITID",
                table: "BUSINESS_UNITS",
                newName: "IX_BUSINESS_UNITS_PARENT_BUSINESS_UNIT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_BusinessUnits_LEGALENTITYID",
                table: "BUSINESS_UNITS",
                newName: "IX_BUSINESS_UNITS_LEGAL_ENTITY_ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_TEAMS",
                table: "TEAMS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_SITES",
                table: "SITES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_DEPARTMENTS",
                table: "DEPARTMENTS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BRANCHES",
                table: "BRANCHES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LEGAL_ENTITIES",
                table: "LEGAL_ENTITIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BUSINESS_UNITS",
                table: "BUSINESS_UNITS",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_BRANCHES_BUSINESS_UNITS_BUSINESS_UNIT_ID",
                table: "BRANCHES",
                column: "BUSINESS_UNIT_ID",
                principalTable: "BUSINESS_UNITS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BUSINESS_UNITS_BUSINESS_UNITS_PARENT_BUSINESS_UNIT_ID",
                table: "BUSINESS_UNITS",
                column: "PARENT_BUSINESS_UNIT_ID",
                principalTable: "BUSINESS_UNITS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BUSINESS_UNITS_LEGAL_ENTITIES_LEGAL_ENTITY_ID",
                table: "BUSINESS_UNITS",
                column: "LEGAL_ENTITY_ID",
                principalTable: "LEGAL_ENTITIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DEPARTMENTS_BRANCHES_BRANCH_ID",
                table: "DEPARTMENTS",
                column: "BRANCH_ID",
                principalTable: "BRANCHES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_DEPARTMENTS_DEPARTMENTS_PARENT_DEPARTMENT_ID",
                table: "DEPARTMENTS",
                column: "PARENT_DEPARTMENT_ID",
                principalTable: "DEPARTMENTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SITES_BRANCHES_BRANCH_ID",
                table: "SITES",
                column: "BRANCH_ID",
                principalTable: "BRANCHES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TEAMS_DEPARTMENTS_DEPARTMENT_ID",
                table: "TEAMS",
                column: "DEPARTMENT_ID",
                principalTable: "DEPARTMENTS",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_BRANCHES_BUSINESS_UNITS_BUSINESS_UNIT_ID",
                table: "BRANCHES");

            migrationBuilder.DropForeignKey(
                name: "FK_BUSINESS_UNITS_BUSINESS_UNITS_PARENT_BUSINESS_UNIT_ID",
                table: "BUSINESS_UNITS");

            migrationBuilder.DropForeignKey(
                name: "FK_BUSINESS_UNITS_LEGAL_ENTITIES_LEGAL_ENTITY_ID",
                table: "BUSINESS_UNITS");

            migrationBuilder.DropForeignKey(
                name: "FK_DEPARTMENTS_BRANCHES_BRANCH_ID",
                table: "DEPARTMENTS");

            migrationBuilder.DropForeignKey(
                name: "FK_DEPARTMENTS_DEPARTMENTS_PARENT_DEPARTMENT_ID",
                table: "DEPARTMENTS");

            migrationBuilder.DropForeignKey(
                name: "FK_SITES_BRANCHES_BRANCH_ID",
                table: "SITES");

            migrationBuilder.DropForeignKey(
                name: "FK_TEAMS_DEPARTMENTS_DEPARTMENT_ID",
                table: "TEAMS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_TEAMS",
                table: "TEAMS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_SITES",
                table: "SITES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_DEPARTMENTS",
                table: "DEPARTMENTS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BRANCHES",
                table: "BRANCHES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_LEGAL_ENTITIES",
                table: "LEGAL_ENTITIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_BUSINESS_UNITS",
                table: "BUSINESS_UNITS");

            migrationBuilder.RenameTable(
                name: "TEAMS",
                newName: "Teams");

            migrationBuilder.RenameTable(
                name: "SITES",
                newName: "Sites");

            migrationBuilder.RenameTable(
                name: "DEPARTMENTS",
                newName: "Departments");

            migrationBuilder.RenameTable(
                name: "BRANCHES",
                newName: "Branches");

            migrationBuilder.RenameTable(
                name: "LEGAL_ENTITIES",
                newName: "LegalEntities");

            migrationBuilder.RenameTable(
                name: "BUSINESS_UNITS",
                newName: "BusinessUnits");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "Teams",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "Teams",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "Teams",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "Teams",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "Teams",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DEPARTMENT_ID",
                table: "Teams",
                newName: "DEPARTMENTID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "Teams",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "Teams",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "Teams",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "Teams",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_TEAMS_TENANT_ID",
                table: "Teams",
                newName: "IX_Teams_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_TEAMS_DEPARTMENT_ID",
                table: "Teams",
                newName: "IX_Teams_DEPARTMENTID");

            migrationBuilder.RenameColumn(
                name: "TIME_ZONE",
                table: "Sites",
                newName: "TIMEZONE");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "Sites",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "Sites",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "Sites",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "Sites",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "Sites",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "Sites",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "Sites",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "Sites",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "Sites",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BRANCH_ID",
                table: "Sites",
                newName: "BRANCHID");

            migrationBuilder.RenameIndex(
                name: "IX_SITES_TENANT_ID",
                table: "Sites",
                newName: "IX_Sites_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_SITES_BRANCH_ID",
                table: "Sites",
                newName: "IX_Sites_BRANCHID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "Departments",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PARENT_DEPARTMENT_ID",
                table: "Departments",
                newName: "PARENTDEPARTMENTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "Departments",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "Departments",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "Departments",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "Departments",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "Departments",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "Departments",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "Departments",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "Departments",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BRANCH_ID",
                table: "Departments",
                newName: "BRANCHID");

            migrationBuilder.RenameIndex(
                name: "IX_DEPARTMENTS_TENANT_ID",
                table: "Departments",
                newName: "IX_Departments_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_DEPARTMENTS_PARENT_DEPARTMENT_ID",
                table: "Departments",
                newName: "IX_Departments_PARENTDEPARTMENTID");

            migrationBuilder.RenameIndex(
                name: "IX_DEPARTMENTS_BRANCH_ID",
                table: "Departments",
                newName: "IX_Departments_BRANCHID");

            migrationBuilder.RenameColumn(
                name: "TIME_ZONE",
                table: "Branches",
                newName: "TIMEZONE");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "Branches",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "Branches",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "Branches",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "Branches",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "Branches",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "Branches",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "Branches",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "Branches",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "Branches",
                newName: "CREATEDAT");

            migrationBuilder.RenameColumn(
                name: "BUSINESS_UNIT_ID",
                table: "Branches",
                newName: "BUSINESSUNITID");

            migrationBuilder.RenameIndex(
                name: "IX_BRANCHES_TENANT_ID",
                table: "Branches",
                newName: "IX_Branches_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_BRANCHES_BUSINESS_UNIT_ID",
                table: "Branches",
                newName: "IX_Branches_BUSINESSUNITID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "LegalEntities",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "REGISTRATION_NUMBER",
                table: "LegalEntities",
                newName: "REGISTRATIONNUMBER");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "LegalEntities",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "LegalEntities",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "LegalEntities",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "LegalEntities",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "LegalEntities",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "LegalEntities",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DEFAULT_TIME_ZONE",
                table: "LegalEntities",
                newName: "DEFAULTTIMEZONE");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "LegalEntities",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "LegalEntities",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_LEGAL_ENTITIES_TENANT_ID",
                table: "LegalEntities",
                newName: "IX_LegalEntities_TENANTID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "BusinessUnits",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PARENT_BUSINESS_UNIT_ID",
                table: "BusinessUnits",
                newName: "PARENTBUSINESSUNITID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "BusinessUnits",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "BusinessUnits",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LEGAL_ENTITY_ID",
                table: "BusinessUnits",
                newName: "LEGALENTITYID");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "BusinessUnits",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "BusinessUnits",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "BusinessUnits",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "BusinessUnits",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "BusinessUnits",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "BusinessUnits",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_BUSINESS_UNITS_TENANT_ID",
                table: "BusinessUnits",
                newName: "IX_BusinessUnits_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_BUSINESS_UNITS_PARENT_BUSINESS_UNIT_ID",
                table: "BusinessUnits",
                newName: "IX_BusinessUnits_PARENTBUSINESSUNITID");

            migrationBuilder.RenameIndex(
                name: "IX_BUSINESS_UNITS_LEGAL_ENTITY_ID",
                table: "BusinessUnits",
                newName: "IX_BusinessUnits_LEGALENTITYID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Teams",
                table: "Teams",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Sites",
                table: "Sites",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Departments",
                table: "Departments",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Branches",
                table: "Branches",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_LegalEntities",
                table: "LegalEntities",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_BusinessUnits",
                table: "BusinessUnits",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_Branches_BusinessUnits_BUSINESSUNITID",
                table: "Branches",
                column: "BUSINESSUNITID",
                principalTable: "BusinessUnits",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessUnits_BusinessUnits_PARENTBUSINESSUNITID",
                table: "BusinessUnits",
                column: "PARENTBUSINESSUNITID",
                principalTable: "BusinessUnits",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_BusinessUnits_LegalEntities_LEGALENTITYID",
                table: "BusinessUnits",
                column: "LEGALENTITYID",
                principalTable: "LegalEntities",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Departments_Branches_BRANCHID",
                table: "Departments",
                column: "BRANCHID",
                principalTable: "Branches",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Departments_Departments_PARENTDEPARTMENTID",
                table: "Departments",
                column: "PARENTDEPARTMENTID",
                principalTable: "Departments",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Sites_Branches_BRANCHID",
                table: "Sites",
                column: "BRANCHID",
                principalTable: "Branches",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Teams_Departments_DEPARTMENTID",
                table: "Teams",
                column: "DEPARTMENTID",
                principalTable: "Departments",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
