using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.Oracle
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
                name: "FK_ContactPoints_Parties_PARTYID",
                table: "ContactPoints");

            migrationBuilder.DropForeignKey(
                name: "FK_MergeCandidates_Parties_DUPLICATEPARTYID",
                table: "MergeCandidates");

            migrationBuilder.DropForeignKey(
                name: "FK_MergeCandidates_Parties_PRIMARYPARTYID",
                table: "MergeCandidates");

            migrationBuilder.DropForeignKey(
                name: "FK_PartyOrganizations_Parties_PARTYID",
                table: "PartyOrganizations");

            migrationBuilder.DropForeignKey(
                name: "FK_PartyPeople_Parties_PARTYID",
                table: "PartyPeople");

            migrationBuilder.DropForeignKey(
                name: "FK_PartyRelationships_Parties_SOURCEPARTYID",
                table: "PartyRelationships");

            migrationBuilder.DropForeignKey(
                name: "FK_PartyRelationships_Parties_TARGETPARTYID",
                table: "PartyRelationships");

            migrationBuilder.DropForeignKey(
                name: "FK_PartyRoles_Parties_PARTYID",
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
                newName: "PARTIES");

            migrationBuilder.RenameTable(
                name: "PartyRoles",
                newName: "PARTY_ROLES");

            migrationBuilder.RenameTable(
                name: "PartyRelationships",
                newName: "PARTY_RELATIONSHIPS");

            migrationBuilder.RenameTable(
                name: "PartyPeople",
                newName: "PARTY_PEOPLE");

            migrationBuilder.RenameTable(
                name: "PartyOrganizations",
                newName: "PARTY_ORGANIZATIONS");

            migrationBuilder.RenameTable(
                name: "MergeCandidates",
                newName: "MERGE_CANDIDATES");

            migrationBuilder.RenameTable(
                name: "ContactPoints",
                newName: "CONTACT_POINTS");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PARTIES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PARTIES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PARTIES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LINKEDUSERID",
                table: "PARTIES",
                newName: "LINKED_USER_ID");

            migrationBuilder.RenameColumn(
                name: "LINKEDADMINID",
                table: "PARTIES",
                newName: "LINKED_ADMIN_ID");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PARTIES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PARTIES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISPLAYNAME",
                table: "PARTIES",
                newName: "DISPLAY_NAME");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PARTIES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PARTIES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PARTIES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PARTIES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_Parties_TENANTID",
                table: "PARTIES",
                newName: "IX_PARTIES_TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "VALIDTO",
                table: "PARTY_ROLES",
                newName: "VALID_TO");

            migrationBuilder.RenameColumn(
                name: "VALIDFROM",
                table: "PARTY_ROLES",
                newName: "VALID_FROM");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PARTY_ROLES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "ROLETYPE",
                table: "PARTY_ROLES",
                newName: "ROLE_TYPE");

            migrationBuilder.RenameColumn(
                name: "PARTYID",
                table: "PARTY_ROLES",
                newName: "PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PARTY_ROLES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PARTY_ROLES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PARTY_ROLES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PARTY_ROLES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PARTY_ROLES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PARTY_ROLES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PARTY_ROLES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PARTY_ROLES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PartyRoles_TENANTID",
                table: "PARTY_ROLES",
                newName: "IX_PARTY_ROLES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PartyRoles_PARTYID",
                table: "PARTY_ROLES",
                newName: "IX_PARTY_ROLES_PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "VALIDTO",
                table: "PARTY_RELATIONSHIPS",
                newName: "VALID_TO");

            migrationBuilder.RenameColumn(
                name: "VALIDFROM",
                table: "PARTY_RELATIONSHIPS",
                newName: "VALID_FROM");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PARTY_RELATIONSHIPS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TARGETPARTYID",
                table: "PARTY_RELATIONSHIPS",
                newName: "TARGET_PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "SOURCEPARTYID",
                table: "PARTY_RELATIONSHIPS",
                newName: "SOURCE_PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "RELATIONSHIPTYPE",
                table: "PARTY_RELATIONSHIPS",
                newName: "RELATIONSHIP_TYPE");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PARTY_RELATIONSHIPS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PARTY_RELATIONSHIPS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PARTY_RELATIONSHIPS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PARTY_RELATIONSHIPS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PARTY_RELATIONSHIPS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PARTY_RELATIONSHIPS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PARTY_RELATIONSHIPS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PARTY_RELATIONSHIPS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PartyRelationships_TENANTID",
                table: "PARTY_RELATIONSHIPS",
                newName: "IX_PARTY_RELATIONSHIPS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PartyRelationships_TARGETPARTYID",
                table: "PARTY_RELATIONSHIPS",
                newName: "IX_PARTY_RELATIONSHIPS_TARGET_PARTY_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PartyRelationships_SOURCEPARTYID",
                table: "PARTY_RELATIONSHIPS",
                newName: "IX_PARTY_RELATIONSHIPS_SOURCE_PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PARTY_PEOPLE",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PARTYID",
                table: "PARTY_PEOPLE",
                newName: "PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PARTY_PEOPLE",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PARTY_PEOPLE",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LASTNAME",
                table: "PARTY_PEOPLE",
                newName: "LAST_NAME");

            migrationBuilder.RenameColumn(
                name: "ISMINOR",
                table: "PARTY_PEOPLE",
                newName: "IS_MINOR");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PARTY_PEOPLE",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PARTY_PEOPLE",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "FIRSTNAME",
                table: "PARTY_PEOPLE",
                newName: "FIRST_NAME");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PARTY_PEOPLE",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PARTY_PEOPLE",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "DATEOFBIRTH",
                table: "PARTY_PEOPLE",
                newName: "DATE_OF_BIRTH");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PARTY_PEOPLE",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PARTY_PEOPLE",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PartyPeople_TENANTID",
                table: "PARTY_PEOPLE",
                newName: "IX_PARTY_PEOPLE_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PartyPeople_PARTYID",
                table: "PARTY_PEOPLE",
                newName: "IX_PARTY_PEOPLE_PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "PARTY_ORGANIZATIONS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "TAXID",
                table: "PARTY_ORGANIZATIONS",
                newName: "TAX_ID");

            migrationBuilder.RenameColumn(
                name: "PARTYID",
                table: "PARTY_ORGANIZATIONS",
                newName: "PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "PARTY_ORGANIZATIONS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "PARTY_ORGANIZATIONS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "LEGALNAME",
                table: "PARTY_ORGANIZATIONS",
                newName: "LEGAL_NAME");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "PARTY_ORGANIZATIONS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "PARTY_ORGANIZATIONS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "PARTY_ORGANIZATIONS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "PARTY_ORGANIZATIONS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "PARTY_ORGANIZATIONS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "PARTY_ORGANIZATIONS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_PartyOrganizations_TENANTID",
                table: "PARTY_ORGANIZATIONS",
                newName: "IX_PARTY_ORGANIZATIONS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_PartyOrganizations_PARTYID",
                table: "PARTY_ORGANIZATIONS",
                newName: "IX_PARTY_ORGANIZATIONS_PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "MERGE_CANDIDATES",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PRIMARYPARTYID",
                table: "MERGE_CANDIDATES",
                newName: "PRIMARY_PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "MERGE_CANDIDATES",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "MERGE_CANDIDATES",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "MATCHSCORE",
                table: "MERGE_CANDIDATES",
                newName: "MATCH_SCORE");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "MERGE_CANDIDATES",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "MERGE_CANDIDATES",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DUPLICATEPARTYID",
                table: "MERGE_CANDIDATES",
                newName: "DUPLICATE_PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "MERGE_CANDIDATES",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "MERGE_CANDIDATES",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "MERGE_CANDIDATES",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "MERGE_CANDIDATES",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_MergeCandidates_TENANTID",
                table: "MERGE_CANDIDATES",
                newName: "IX_MERGE_CANDIDATES_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_MergeCandidates_PRIMARYPARTYID",
                table: "MERGE_CANDIDATES",
                newName: "IX_MERGE_CANDIDATES_PRIMARY_PARTY_ID");

            migrationBuilder.RenameIndex(
                name: "IX_MergeCandidates_DUPLICATEPARTYID",
                table: "MERGE_CANDIDATES",
                newName: "IX_MERGE_CANDIDATES_DUPLICATE_PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "TENANTID",
                table: "CONTACT_POINTS",
                newName: "TENANT_ID");

            migrationBuilder.RenameColumn(
                name: "PARTYID",
                table: "CONTACT_POINTS",
                newName: "PARTY_ID");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDBY",
                table: "CONTACT_POINTS",
                newName: "MODIFIED_BY");

            migrationBuilder.RenameColumn(
                name: "MODIFIEDAT",
                table: "CONTACT_POINTS",
                newName: "MODIFIED_AT");

            migrationBuilder.RenameColumn(
                name: "ISPRIMARY",
                table: "CONTACT_POINTS",
                newName: "IS_PRIMARY");

            migrationBuilder.RenameColumn(
                name: "ISDELETED",
                table: "CONTACT_POINTS",
                newName: "IS_DELETED");

            migrationBuilder.RenameColumn(
                name: "ISACTIVE",
                table: "CONTACT_POINTS",
                newName: "IS_ACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETEDBY",
                table: "CONTACT_POINTS",
                newName: "DELETED_BY");

            migrationBuilder.RenameColumn(
                name: "DELETEDAT",
                table: "CONTACT_POINTS",
                newName: "DELETED_AT");

            migrationBuilder.RenameColumn(
                name: "CREATEDBY",
                table: "CONTACT_POINTS",
                newName: "CREATED_BY");

            migrationBuilder.RenameColumn(
                name: "CREATEDAT",
                table: "CONTACT_POINTS",
                newName: "CREATED_AT");

            migrationBuilder.RenameIndex(
                name: "IX_ContactPoints_TENANTID",
                table: "CONTACT_POINTS",
                newName: "IX_CONTACT_POINTS_TENANT_ID");

            migrationBuilder.RenameIndex(
                name: "IX_ContactPoints_PARTYID",
                table: "CONTACT_POINTS",
                newName: "IX_CONTACT_POINTS_PARTY_ID");

            migrationBuilder.AlterColumn<decimal>(
                name: "MATCH_SCORE",
                table: "MERGE_CANDIDATES",
                type: "DECIMAL(18, 2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "DECIMAL(18,2)");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PARTIES",
                table: "PARTIES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PARTY_ROLES",
                table: "PARTY_ROLES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PARTY_RELATIONSHIPS",
                table: "PARTY_RELATIONSHIPS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PARTY_PEOPLE",
                table: "PARTY_PEOPLE",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PARTY_ORGANIZATIONS",
                table: "PARTY_ORGANIZATIONS",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MERGE_CANDIDATES",
                table: "MERGE_CANDIDATES",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_CONTACT_POINTS",
                table: "CONTACT_POINTS",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_CONTACT_POINTS_PARTIES_PARTY_ID",
                table: "CONTACT_POINTS",
                column: "PARTY_ID",
                principalTable: "PARTIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MERGE_CANDIDATES_PARTIES_DUPLICATE_PARTY_ID",
                table: "MERGE_CANDIDATES",
                column: "DUPLICATE_PARTY_ID",
                principalTable: "PARTIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MERGE_CANDIDATES_PARTIES_PRIMARY_PARTY_ID",
                table: "MERGE_CANDIDATES",
                column: "PRIMARY_PARTY_ID",
                principalTable: "PARTIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PARTY_ORGANIZATIONS_PARTIES_PARTY_ID",
                table: "PARTY_ORGANIZATIONS",
                column: "PARTY_ID",
                principalTable: "PARTIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PARTY_PEOPLE_PARTIES_PARTY_ID",
                table: "PARTY_PEOPLE",
                column: "PARTY_ID",
                principalTable: "PARTIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PARTY_RELATIONSHIPS_PARTIES_SOURCE_PARTY_ID",
                table: "PARTY_RELATIONSHIPS",
                column: "SOURCE_PARTY_ID",
                principalTable: "PARTIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PARTY_RELATIONSHIPS_PARTIES_TARGET_PARTY_ID",
                table: "PARTY_RELATIONSHIPS",
                column: "TARGET_PARTY_ID",
                principalTable: "PARTIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PARTY_ROLES_PARTIES_PARTY_ID",
                table: "PARTY_ROLES",
                column: "PARTY_ID",
                principalTable: "PARTIES",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_CONTACT_POINTS_PARTIES_PARTY_ID",
                table: "CONTACT_POINTS");

            migrationBuilder.DropForeignKey(
                name: "FK_MERGE_CANDIDATES_PARTIES_DUPLICATE_PARTY_ID",
                table: "MERGE_CANDIDATES");

            migrationBuilder.DropForeignKey(
                name: "FK_MERGE_CANDIDATES_PARTIES_PRIMARY_PARTY_ID",
                table: "MERGE_CANDIDATES");

            migrationBuilder.DropForeignKey(
                name: "FK_PARTY_ORGANIZATIONS_PARTIES_PARTY_ID",
                table: "PARTY_ORGANIZATIONS");

            migrationBuilder.DropForeignKey(
                name: "FK_PARTY_PEOPLE_PARTIES_PARTY_ID",
                table: "PARTY_PEOPLE");

            migrationBuilder.DropForeignKey(
                name: "FK_PARTY_RELATIONSHIPS_PARTIES_SOURCE_PARTY_ID",
                table: "PARTY_RELATIONSHIPS");

            migrationBuilder.DropForeignKey(
                name: "FK_PARTY_RELATIONSHIPS_PARTIES_TARGET_PARTY_ID",
                table: "PARTY_RELATIONSHIPS");

            migrationBuilder.DropForeignKey(
                name: "FK_PARTY_ROLES_PARTIES_PARTY_ID",
                table: "PARTY_ROLES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PARTIES",
                table: "PARTIES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PARTY_ROLES",
                table: "PARTY_ROLES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PARTY_RELATIONSHIPS",
                table: "PARTY_RELATIONSHIPS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PARTY_PEOPLE",
                table: "PARTY_PEOPLE");

            migrationBuilder.DropPrimaryKey(
                name: "PK_PARTY_ORGANIZATIONS",
                table: "PARTY_ORGANIZATIONS");

            migrationBuilder.DropPrimaryKey(
                name: "PK_MERGE_CANDIDATES",
                table: "MERGE_CANDIDATES");

            migrationBuilder.DropPrimaryKey(
                name: "PK_CONTACT_POINTS",
                table: "CONTACT_POINTS");

            migrationBuilder.RenameTable(
                name: "PARTIES",
                newName: "Parties");

            migrationBuilder.RenameTable(
                name: "PARTY_ROLES",
                newName: "PartyRoles");

            migrationBuilder.RenameTable(
                name: "PARTY_RELATIONSHIPS",
                newName: "PartyRelationships");

            migrationBuilder.RenameTable(
                name: "PARTY_PEOPLE",
                newName: "PartyPeople");

            migrationBuilder.RenameTable(
                name: "PARTY_ORGANIZATIONS",
                newName: "PartyOrganizations");

            migrationBuilder.RenameTable(
                name: "MERGE_CANDIDATES",
                newName: "MergeCandidates");

            migrationBuilder.RenameTable(
                name: "CONTACT_POINTS",
                newName: "ContactPoints");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "Parties",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "Parties",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "Parties",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LINKED_USER_ID",
                table: "Parties",
                newName: "LINKEDUSERID");

            migrationBuilder.RenameColumn(
                name: "LINKED_ADMIN_ID",
                table: "Parties",
                newName: "LINKEDADMINID");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "Parties",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "Parties",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DISPLAY_NAME",
                table: "Parties",
                newName: "DISPLAYNAME");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "Parties",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "Parties",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "Parties",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "Parties",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PARTIES_TENANT_ID",
                table: "Parties",
                newName: "IX_Parties_TENANTID");

            migrationBuilder.RenameColumn(
                name: "VALID_TO",
                table: "PartyRoles",
                newName: "VALIDTO");

            migrationBuilder.RenameColumn(
                name: "VALID_FROM",
                table: "PartyRoles",
                newName: "VALIDFROM");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PartyRoles",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "ROLE_TYPE",
                table: "PartyRoles",
                newName: "ROLETYPE");

            migrationBuilder.RenameColumn(
                name: "PARTY_ID",
                table: "PartyRoles",
                newName: "PARTYID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PartyRoles",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PartyRoles",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PartyRoles",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PartyRoles",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PartyRoles",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PartyRoles",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PartyRoles",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PartyRoles",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PARTY_ROLES_TENANT_ID",
                table: "PartyRoles",
                newName: "IX_PartyRoles_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_PARTY_ROLES_PARTY_ID",
                table: "PartyRoles",
                newName: "IX_PartyRoles_PARTYID");

            migrationBuilder.RenameColumn(
                name: "VALID_TO",
                table: "PartyRelationships",
                newName: "VALIDTO");

            migrationBuilder.RenameColumn(
                name: "VALID_FROM",
                table: "PartyRelationships",
                newName: "VALIDFROM");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PartyRelationships",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "TARGET_PARTY_ID",
                table: "PartyRelationships",
                newName: "TARGETPARTYID");

            migrationBuilder.RenameColumn(
                name: "SOURCE_PARTY_ID",
                table: "PartyRelationships",
                newName: "SOURCEPARTYID");

            migrationBuilder.RenameColumn(
                name: "RELATIONSHIP_TYPE",
                table: "PartyRelationships",
                newName: "RELATIONSHIPTYPE");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PartyRelationships",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PartyRelationships",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PartyRelationships",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PartyRelationships",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PartyRelationships",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PartyRelationships",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PartyRelationships",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PartyRelationships",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PARTY_RELATIONSHIPS_TENANT_ID",
                table: "PartyRelationships",
                newName: "IX_PartyRelationships_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_PARTY_RELATIONSHIPS_TARGET_PARTY_ID",
                table: "PartyRelationships",
                newName: "IX_PartyRelationships_TARGETPARTYID");

            migrationBuilder.RenameIndex(
                name: "IX_PARTY_RELATIONSHIPS_SOURCE_PARTY_ID",
                table: "PartyRelationships",
                newName: "IX_PartyRelationships_SOURCEPARTYID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PartyPeople",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PARTY_ID",
                table: "PartyPeople",
                newName: "PARTYID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PartyPeople",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PartyPeople",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LAST_NAME",
                table: "PartyPeople",
                newName: "LASTNAME");

            migrationBuilder.RenameColumn(
                name: "IS_MINOR",
                table: "PartyPeople",
                newName: "ISMINOR");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PartyPeople",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PartyPeople",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "FIRST_NAME",
                table: "PartyPeople",
                newName: "FIRSTNAME");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PartyPeople",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PartyPeople",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "DATE_OF_BIRTH",
                table: "PartyPeople",
                newName: "DATEOFBIRTH");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PartyPeople",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PartyPeople",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PARTY_PEOPLE_TENANT_ID",
                table: "PartyPeople",
                newName: "IX_PartyPeople_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_PARTY_PEOPLE_PARTY_ID",
                table: "PartyPeople",
                newName: "IX_PartyPeople_PARTYID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "PartyOrganizations",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "TAX_ID",
                table: "PartyOrganizations",
                newName: "TAXID");

            migrationBuilder.RenameColumn(
                name: "PARTY_ID",
                table: "PartyOrganizations",
                newName: "PARTYID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "PartyOrganizations",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "PartyOrganizations",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "LEGAL_NAME",
                table: "PartyOrganizations",
                newName: "LEGALNAME");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "PartyOrganizations",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "PartyOrganizations",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "PartyOrganizations",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "PartyOrganizations",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "PartyOrganizations",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "PartyOrganizations",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_PARTY_ORGANIZATIONS_TENANT_ID",
                table: "PartyOrganizations",
                newName: "IX_PartyOrganizations_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_PARTY_ORGANIZATIONS_PARTY_ID",
                table: "PartyOrganizations",
                newName: "IX_PartyOrganizations_PARTYID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "MergeCandidates",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PRIMARY_PARTY_ID",
                table: "MergeCandidates",
                newName: "PRIMARYPARTYID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "MergeCandidates",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "MergeCandidates",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "MATCH_SCORE",
                table: "MergeCandidates",
                newName: "MATCHSCORE");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "MergeCandidates",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "MergeCandidates",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DUPLICATE_PARTY_ID",
                table: "MergeCandidates",
                newName: "DUPLICATEPARTYID");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "MergeCandidates",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "MergeCandidates",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "MergeCandidates",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "MergeCandidates",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_MERGE_CANDIDATES_TENANT_ID",
                table: "MergeCandidates",
                newName: "IX_MergeCandidates_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_MERGE_CANDIDATES_PRIMARY_PARTY_ID",
                table: "MergeCandidates",
                newName: "IX_MergeCandidates_PRIMARYPARTYID");

            migrationBuilder.RenameIndex(
                name: "IX_MERGE_CANDIDATES_DUPLICATE_PARTY_ID",
                table: "MergeCandidates",
                newName: "IX_MergeCandidates_DUPLICATEPARTYID");

            migrationBuilder.RenameColumn(
                name: "TENANT_ID",
                table: "ContactPoints",
                newName: "TENANTID");

            migrationBuilder.RenameColumn(
                name: "PARTY_ID",
                table: "ContactPoints",
                newName: "PARTYID");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_BY",
                table: "ContactPoints",
                newName: "MODIFIEDBY");

            migrationBuilder.RenameColumn(
                name: "MODIFIED_AT",
                table: "ContactPoints",
                newName: "MODIFIEDAT");

            migrationBuilder.RenameColumn(
                name: "IS_PRIMARY",
                table: "ContactPoints",
                newName: "ISPRIMARY");

            migrationBuilder.RenameColumn(
                name: "IS_DELETED",
                table: "ContactPoints",
                newName: "ISDELETED");

            migrationBuilder.RenameColumn(
                name: "IS_ACTIVE",
                table: "ContactPoints",
                newName: "ISACTIVE");

            migrationBuilder.RenameColumn(
                name: "DELETED_BY",
                table: "ContactPoints",
                newName: "DELETEDBY");

            migrationBuilder.RenameColumn(
                name: "DELETED_AT",
                table: "ContactPoints",
                newName: "DELETEDAT");

            migrationBuilder.RenameColumn(
                name: "CREATED_BY",
                table: "ContactPoints",
                newName: "CREATEDBY");

            migrationBuilder.RenameColumn(
                name: "CREATED_AT",
                table: "ContactPoints",
                newName: "CREATEDAT");

            migrationBuilder.RenameIndex(
                name: "IX_CONTACT_POINTS_TENANT_ID",
                table: "ContactPoints",
                newName: "IX_ContactPoints_TENANTID");

            migrationBuilder.RenameIndex(
                name: "IX_CONTACT_POINTS_PARTY_ID",
                table: "ContactPoints",
                newName: "IX_ContactPoints_PARTYID");

            migrationBuilder.AlterColumn<decimal>(
                name: "MATCHSCORE",
                table: "MergeCandidates",
                type: "DECIMAL(18,2)",
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "DECIMAL(18, 2)");

            migrationBuilder.AddPrimaryKey(
                name: "PK_Parties",
                table: "Parties",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PartyRoles",
                table: "PartyRoles",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PartyRelationships",
                table: "PartyRelationships",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PartyPeople",
                table: "PartyPeople",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_PartyOrganizations",
                table: "PartyOrganizations",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_MergeCandidates",
                table: "MergeCandidates",
                column: "ID");

            migrationBuilder.AddPrimaryKey(
                name: "PK_ContactPoints",
                table: "ContactPoints",
                column: "ID");

            migrationBuilder.AddForeignKey(
                name: "FK_ContactPoints_Parties_PARTYID",
                table: "ContactPoints",
                column: "PARTYID",
                principalTable: "Parties",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_MergeCandidates_Parties_DUPLICATEPARTYID",
                table: "MergeCandidates",
                column: "DUPLICATEPARTYID",
                principalTable: "Parties",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_MergeCandidates_Parties_PRIMARYPARTYID",
                table: "MergeCandidates",
                column: "PRIMARYPARTYID",
                principalTable: "Parties",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PartyOrganizations_Parties_PARTYID",
                table: "PartyOrganizations",
                column: "PARTYID",
                principalTable: "Parties",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PartyPeople_Parties_PARTYID",
                table: "PartyPeople",
                column: "PARTYID",
                principalTable: "Parties",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_PartyRelationships_Parties_SOURCEPARTYID",
                table: "PartyRelationships",
                column: "SOURCEPARTYID",
                principalTable: "Parties",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PartyRelationships_Parties_TARGETPARTYID",
                table: "PartyRelationships",
                column: "TARGETPARTYID",
                principalTable: "Parties",
                principalColumn: "ID",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_PartyRoles_Parties_PARTYID",
                table: "PartyRoles",
                column: "PARTYID",
                principalTable: "Parties",
                principalColumn: "ID",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
