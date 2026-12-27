using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Contacts.Infrastructure.Migrations.SqlServer
{
    /// <summary>
    /// Reversible zero-drop cutover moving all 15 PartyKernel tables from schema
    /// <c>[partykernel]</c> to <c>[contacts]</c>, renaming 9 tables, 12 columns (D-COL Option A),
    /// 9 PKs, 11 FKs, 1 CHECK constraint, and 21 indexes in-place via typed EF Core rename
    /// operations (raw SQL retained only for the fail-closed <c>THROW 51200/51201/51202</c>
    /// schema-binding guard and PK/FK/CHECK constraint renames).
    /// Fails closed if any enabled OR disabled <c>SCHEMABINDING</c> security policy or
    /// schema-bound TVF/view still binds the source schema — NEVER drops policies inside EF.
    /// Pre-step: run <c>scripe db rls apply -m PartyKernel --mode off</c> (Up) or
    /// <c>-m Contacts --mode off</c> (Down). Post-step: re-apply <c>--mode enforce</c>.
    /// </summary>
    public partial class RenamePartyKernelToContacts : Migration
    {
        private static readonly (string OldName, string NewName)[] AllTableMoves =
        [
            ("IdempotencyReceipts", "IdempotencyReceipts"),
            ("InboxMessages", "InboxMessages"),
            ("OutboxMessages", "OutboxMessages"),
            ("ContactPoints", "ContactPoints"),
            ("ContactPointCreateReceipts", "ContactPointCreateReceipts"),
            ("MergeCandidates", "MergeCandidates"),
            ("Parties", "Contacts"),
            ("PartyOrganizations", "OrganizationProfiles"),
            ("PartyOrganizationCreateReceipts", "OrganizationProfileCreateReceipts"),
            ("PartyPeople", "PersonProfiles"),
            ("PartyPersonCreateReceipts", "PersonProfileCreateReceipts"),
            ("PartyRelationships", "ContactRelationships"),
            ("PartyRoles", "ContactRoles"),
            ("PartyTenantUsages", "ContactTenantUsages"),
            ("PartyLookupSearchTerms", "ContactLookupSearchTerms"),
        ];

        private static readonly (string TableNew, string OldCol, string NewCol)[] ColumnRenames =
        [
            ("ContactPoints", "PartyId", "ContactId"),
            ("MergeCandidates", "PrimaryPartyId", "PrimaryContactId"),
            ("MergeCandidates", "DuplicatePartyId", "DuplicateContactId"),
            ("OrganizationProfiles", "PartyId", "ContactId"),
            ("OrganizationProfileCreateReceipts", "PartyId", "ContactId"),
            ("PersonProfiles", "PartyId", "ContactId"),
            ("PersonProfileCreateReceipts", "PartyId", "ContactId"),
            ("ContactRelationships", "SourcePartyId", "SourceContactId"),
            ("ContactRelationships", "TargetPartyId", "TargetContactId"),
            ("ContactRoles", "PartyId", "ContactId"),
            ("ContactLookupSearchTerms", "PartyId", "ContactId"),
            ("ContactLookupSearchTerms", "PartyType", "ContactType"),
        ];

        private static readonly (string OldName, string NewName)[] ObjectConstraintRenames =
        [
            // 9 Primary Keys
            ("PK_Parties", "PK_Contacts"),
            ("PK_PartyOrganizations", "PK_OrganizationProfiles"),
            ("PK_PartyOrganizationCreateReceipts", "PK_OrganizationProfileCreateReceipts"),
            ("PK_PartyPeople", "PK_PersonProfiles"),
            ("PK_PartyPersonCreateReceipts", "PK_PersonProfileCreateReceipts"),
            ("PK_PartyRelationships", "PK_ContactRelationships"),
            ("PK_PartyRoles", "PK_ContactRoles"),
            ("PK_PartyTenantUsages", "PK_ContactTenantUsages"),
            ("PK_PartyLookupSearchTerms", "PK_ContactLookupSearchTerms"),
            // 11 Foreign Keys (FK_ContactPointCreateReceipts_ContactPoints_ContactPointId unchanged)
            ("FK_ContactPoints_Parties_PartyId", "FK_ContactPoints_Contacts_ContactId"),
            (
                "FK_MergeCandidates_Parties_DuplicatePartyId",
                "FK_MergeCandidates_Contacts_DuplicateContactId"
            ),
            (
                "FK_MergeCandidates_Parties_PrimaryPartyId",
                "FK_MergeCandidates_Contacts_PrimaryContactId"
            ),
            ("FK_PartyOrganizations_Parties_PartyId", "FK_OrganizationProfiles_Contacts_ContactId"),
            (
                "FK_PartyOrganizationCreateReceipts_Parties_PartyId",
                "FK_OrganizationProfileCreateReceipts_Contacts_ContactId"
            ),
            ("FK_PartyPeople_Parties_PartyId", "FK_PersonProfiles_Contacts_ContactId"),
            (
                "FK_PartyPersonCreateReceipts_Parties_PartyId",
                "FK_PersonProfileCreateReceipts_Contacts_ContactId"
            ),
            (
                "FK_PartyRelationships_Parties_SourcePartyId",
                "FK_ContactRelationships_Contacts_SourceContactId"
            ),
            (
                "FK_PartyRelationships_Parties_TargetPartyId",
                "FK_ContactRelationships_Contacts_TargetContactId"
            ),
            ("FK_PartyRoles_Parties_PartyId", "FK_ContactRoles_Contacts_ContactId"),
            (
                "FK_PartyLookupSearchTerms_Parties_PartyId",
                "FK_ContactLookupSearchTerms_Contacts_ContactId"
            ),
            // 1 Check Constraint (sp_rename OBJECT preserves trusted constraint state)
            (
                "CK_party_tenant_usages_used_nonnegative",
                "CK_contact_tenant_usages_used_nonnegative"
            ),
        ];

        private static readonly (string TableNew, string OldName, string NewName)[] IndexRenames =
        [
            (
                "InboxMessages",
                "IX_partykernel_InboxMessages_ProcessedOn",
                "IX_contacts_InboxMessages_ProcessedOn"
            ),
            (
                "OutboxMessages",
                "IX_partykernel_OutboxMessages_ProcessedOn",
                "IX_contacts_OutboxMessages_ProcessedOn"
            ),
            ("ContactPoints", "IX_ContactPoints_PartyId", "IX_ContactPoints_ContactId"),
            (
                "MergeCandidates",
                "IX_MergeCandidates_DuplicatePartyId",
                "IX_MergeCandidates_DuplicateContactId"
            ),
            (
                "MergeCandidates",
                "IX_MergeCandidates_PrimaryPartyId",
                "IX_MergeCandidates_PrimaryContactId"
            ),
            ("Contacts", "IX_Parties_TenantId", "IX_Contacts_TenantId"),
            (
                "OrganizationProfiles",
                "IX_PartyOrganizations_PartyId",
                "IX_OrganizationProfiles_ContactId"
            ),
            (
                "OrganizationProfiles",
                "IX_PartyOrganizations_TenantId",
                "IX_OrganizationProfiles_TenantId"
            ),
            (
                "OrganizationProfileCreateReceipts",
                "IX_PartyOrganizationCreateReceipts_PartyId",
                "IX_OrganizationProfileCreateReceipts_ContactId"
            ),
            (
                "OrganizationProfileCreateReceipts",
                "IX_PartyOrganizationCreateReceipts_TenantId_KeyHash",
                "IX_OrganizationProfileCreateReceipts_TenantId_KeyHash"
            ),
            ("PersonProfiles", "IX_PartyPeople_PartyId", "IX_PersonProfiles_ContactId"),
            ("PersonProfiles", "IX_PartyPeople_TenantId", "IX_PersonProfiles_TenantId"),
            (
                "PersonProfileCreateReceipts",
                "IX_PartyPersonCreateReceipts_PartyId",
                "IX_PersonProfileCreateReceipts_ContactId"
            ),
            (
                "PersonProfileCreateReceipts",
                "IX_PartyPersonCreateReceipts_TenantId_KeyHash",
                "IX_PersonProfileCreateReceipts_TenantId_KeyHash"
            ),
            (
                "ContactRelationships",
                "IX_PartyRelationships_SourcePartyId",
                "IX_ContactRelationships_SourceContactId"
            ),
            (
                "ContactRelationships",
                "IX_PartyRelationships_TargetPartyId",
                "IX_ContactRelationships_TargetContactId"
            ),
            (
                "ContactRelationships",
                "IX_PartyRelationships_TenantId",
                "IX_ContactRelationships_TenantId"
            ),
            ("ContactRoles", "IX_PartyRoles_PartyId", "IX_ContactRoles_ContactId"),
            ("ContactRoles", "IX_PartyRoles_TenantId", "IX_ContactRoles_TenantId"),
            (
                "ContactTenantUsages",
                "IX_PartyTenantUsages_TenantId",
                "IX_ContactTenantUsages_TenantId"
            ),
            (
                "ContactLookupSearchTerms",
                "IX_PartyLookupSearchTerms_TenantId_PartyType_ProfileVersion_FieldKey_Term_PartyId",
                "IX_ContactLookupSearchTerms_TenantId_ContactType_ProfileVersion_FieldKey_Term_ContactId"
            ),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (migrationBuilder.ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            {
                throw new System.NotSupportedException("This migration requires SqlServer.");
            }

            GuardNoActiveSchemaBinding(migrationBuilder, "partykernel", "PartyKernel");
            migrationBuilder.EnsureSchema(name: "contacts");

            foreach (var (oldName, newName) in AllTableMoves)
            {
                migrationBuilder.RenameTable(
                    name: oldName,
                    schema: "partykernel",
                    newName: newName,
                    newSchema: "contacts"
                );
            }

            foreach (var (tableNew, oldCol, newCol) in ColumnRenames)
            {
                migrationBuilder.RenameColumn(
                    name: oldCol,
                    schema: "contacts",
                    table: tableNew,
                    newName: newCol
                );
            }

            foreach (var (oldName, newName) in ObjectConstraintRenames)
            {
                migrationBuilder.Sql(
                    $"EXEC sys.sp_rename N'[contacts].[{oldName}]', N'{newName}', N'OBJECT';"
                );
            }

            foreach (var (tableNew, oldName, newName) in IndexRenames)
            {
                migrationBuilder.RenameIndex(
                    name: oldName,
                    schema: "contacts",
                    table: tableNew,
                    newName: newName
                );
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            if (migrationBuilder.ActiveProvider != "Microsoft.EntityFrameworkCore.SqlServer")
            {
                throw new System.NotSupportedException("This migration requires SqlServer.");
            }

            GuardNoActiveSchemaBinding(migrationBuilder, "contacts", "Contacts");
            migrationBuilder.EnsureSchema(name: "partykernel");

            for (var i = IndexRenames.Length - 1; i >= 0; i--)
            {
                var (tableNew, oldName, newName) = IndexRenames[i];
                migrationBuilder.RenameIndex(
                    name: newName,
                    schema: "contacts",
                    table: tableNew,
                    newName: oldName
                );
            }

            for (var i = ObjectConstraintRenames.Length - 1; i >= 0; i--)
            {
                var (oldName, newName) = ObjectConstraintRenames[i];
                migrationBuilder.Sql(
                    $"EXEC sys.sp_rename N'[contacts].[{newName}]', N'{oldName}', N'OBJECT';"
                );
            }

            for (var i = ColumnRenames.Length - 1; i >= 0; i--)
            {
                var (tableNew, oldCol, newCol) = ColumnRenames[i];
                migrationBuilder.RenameColumn(
                    name: newCol,
                    schema: "contacts",
                    table: tableNew,
                    newName: oldCol
                );
            }

            for (var i = AllTableMoves.Length - 1; i >= 0; i--)
            {
                var (oldName, newName) = AllTableMoves[i];
                migrationBuilder.RenameTable(
                    name: newName,
                    schema: "contacts",
                    newName: oldName,
                    newSchema: "partykernel"
                );
            }
        }

        private static void GuardNoActiveSchemaBinding(
            MigrationBuilder migrationBuilder,
            string sourceSchema,
            string rlsModuleName
        )
        {
            // SQL Server records the table's own usage CHECK as a schema-bound dependency.
            // It moves with the table and is renamed by this migration in both directions.
            var (usageTable, usageCheck) = sourceSchema switch
            {
                "partykernel" => ("PartyTenantUsages", "CK_party_tenant_usages_used_nonnegative"),
                "contacts" => ("ContactTenantUsages", "CK_contact_tenant_usages_used_nonnegative"),
                _ => throw new System.ArgumentOutOfRangeException(nameof(sourceSchema)),
            };

            migrationBuilder.Sql(
                $"""
                IF ISNULL(HAS_PERMS_BY_NAME(DB_NAME(), 'DATABASE', 'VIEW DEFINITION'), 0) <> 1
                    THROW 51200, N'Contacts schema cutover requires VIEW DEFINITION metadata visibility.', 1;
                IF EXISTS (
                    SELECT 1
                    FROM sys.security_policies AS sp_pol
                    INNER JOIN sys.security_predicates AS sp_pred ON sp_pred.object_id = sp_pol.object_id
                    INNER JOIN sys.objects AS o ON sp_pred.target_object_id = o.object_id
                    WHERE o.schema_id = SCHEMA_ID(N'{sourceSchema}')
                      AND (sp_pol.is_enabled = 1 OR sp_pol.is_schema_bound = 1)
                )
                    THROW 51201, N'Aborting Contacts cutover: active or SCHEMABINDING security policy still targets schema [{sourceSchema}]. Run scripe db rls apply -m {rlsModuleName} --mode off first.', 1;
                IF EXISTS (
                    SELECT 1
                    FROM sys.sql_expression_dependencies AS d
                    INNER JOIN sys.objects AS tgt ON d.referenced_id = tgt.object_id
                    WHERE tgt.schema_id = SCHEMA_ID(N'{sourceSchema}')
                      AND d.is_schema_bound_reference = 1
                      AND NOT EXISTS (
                          SELECT 1
                          FROM sys.check_constraints AS ck
                          WHERE ck.object_id = d.referencing_id
                            AND ck.parent_object_id = tgt.object_id
                            AND tgt.name = N'{usageTable}'
                            AND ck.name = N'{usageCheck}'
                            AND d.referenced_minor_id = COLUMNPROPERTY(tgt.object_id, N'Used', 'ColumnId')
                            AND ck.is_disabled = 0
                            AND ck.is_not_trusted = 0
                      )
                )
                    THROW 51202, N'Aborting Contacts cutover: schema-bound TVF or view still references schema [{sourceSchema}]. Drop bound RLS TVFs via scripe db rls apply -m {rlsModuleName} --mode off first.', 1;
                """
            );
        }
    }
}
