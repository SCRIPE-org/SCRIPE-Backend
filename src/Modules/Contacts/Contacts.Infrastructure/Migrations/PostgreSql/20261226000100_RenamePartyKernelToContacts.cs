using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Contacts.Infrastructure.Migrations.PostgreSql
{
    /// <summary>
    /// Reversible zero-drop cutover moving all 15 PartyKernel tables from schema
    /// <c>partykernel</c> to <c>contacts</c>, renaming 9 tables (incl. quoted mixed-case
    /// <c>"PartyLookupSearchTerms"</c> to <c>contact_lookup_search_terms</c>), 12 columns
    /// (D-COL Option A), 9 PKs, 11 FKs, 1 CHECK constraint, and 21 indexes in-place via
    /// typed EF Core rename operations (raw SQL retained only for PK/FK/CHECK renames).
    /// Preserves all row GUIDs, concurrency tokens, <c>linked_user_id</c> (P02),
    /// <c>linked_customer_account_id</c> (P01), and RLS policies by OID.
    /// </summary>
    public partial class RenamePartyKernelToContacts : Migration
    {
        private static readonly (string OldName, string NewName)[] AllTableMoves =
        [
            ("idempotency_receipts", "idempotency_receipts"),
            ("inbox_messages", "inbox_messages"),
            ("outbox_messages", "outbox_messages"),
            ("contact_points", "contact_points"),
            ("contact_point_create_receipts", "contact_point_create_receipts"),
            ("merge_candidates", "merge_candidates"),
            ("parties", "contacts"),
            ("party_organizations", "organization_profiles"),
            ("party_organization_create_receipts", "organization_profile_create_receipts"),
            ("party_people", "person_profiles"),
            ("party_person_create_receipts", "person_profile_create_receipts"),
            ("party_relationships", "contact_relationships"),
            ("party_roles", "contact_roles"),
            ("party_tenant_usages", "contact_tenant_usages"),
            ("PartyLookupSearchTerms", "contact_lookup_search_terms"),
        ];

        private static readonly (string TableNew, string OldCol, string NewCol)[] ColumnRenames =
        [
            ("contact_points", "party_id", "contact_id"),
            ("merge_candidates", "primary_party_id", "primary_contact_id"),
            ("merge_candidates", "duplicate_party_id", "duplicate_contact_id"),
            ("organization_profiles", "party_id", "contact_id"),
            ("organization_profile_create_receipts", "party_id", "contact_id"),
            ("person_profiles", "party_id", "contact_id"),
            ("person_profile_create_receipts", "party_id", "contact_id"),
            ("contact_relationships", "source_party_id", "source_contact_id"),
            ("contact_relationships", "target_party_id", "target_contact_id"),
            ("contact_roles", "party_id", "contact_id"),
            ("contact_lookup_search_terms", "party_id", "contact_id"),
            ("contact_lookup_search_terms", "party_type", "contact_type"),
        ];

        private static readonly (
            string TableNew,
            string OldName,
            string NewName
        )[] ConstraintRenames =
        [
            // 9 Primary Keys (6 unchanged tables keep identical PK names)
            ("contacts", "PK_parties", "PK_contacts"),
            ("organization_profiles", "PK_party_organizations", "PK_organization_profiles"),
            (
                "organization_profile_create_receipts",
                "PK_party_organization_create_receipts",
                "PK_organization_profile_create_receipts"
            ),
            ("person_profiles", "PK_party_people", "PK_person_profiles"),
            (
                "person_profile_create_receipts",
                "PK_party_person_create_receipts",
                "PK_person_profile_create_receipts"
            ),
            ("contact_relationships", "PK_party_relationships", "PK_contact_relationships"),
            ("contact_roles", "PK_party_roles", "PK_contact_roles"),
            ("contact_tenant_usages", "PK_party_tenant_usages", "PK_contact_tenant_usages"),
            (
                "contact_lookup_search_terms",
                "PK_PartyLookupSearchTerms",
                "PK_contact_lookup_search_terms"
            ),
            // 11 Foreign Keys (FK_contact_point_create_receipts_contact_points_contact_point_~ stays unchanged, 63B)
            (
                "contact_points",
                "FK_contact_points_parties_party_id",
                "FK_contact_points_contacts_contact_id"
            ),
            (
                "merge_candidates",
                "FK_merge_candidates_parties_duplicate_party_id",
                "FK_merge_candidates_contacts_duplicate_contact_id"
            ),
            (
                "merge_candidates",
                "FK_merge_candidates_parties_primary_party_id",
                "FK_merge_candidates_contacts_primary_contact_id"
            ),
            (
                "organization_profiles",
                "FK_party_organizations_parties_party_id",
                "FK_organization_profiles_contacts_contact_id"
            ),
            (
                "organization_profile_create_receipts",
                "FK_party_organization_create_receipts_parties_party_id",
                "FK_organization_profile_create_receipts_contacts_contact_id"
            ),
            (
                "person_profiles",
                "FK_party_people_parties_party_id",
                "FK_person_profiles_contacts_contact_id"
            ),
            (
                "person_profile_create_receipts",
                "FK_party_person_create_receipts_parties_party_id",
                "FK_person_profile_create_receipts_contacts_contact_id"
            ),
            (
                "contact_relationships",
                "FK_party_relationships_parties_source_party_id",
                "FK_contact_relationships_contacts_source_contact_id"
            ),
            (
                "contact_relationships",
                "FK_party_relationships_parties_target_party_id",
                "FK_contact_relationships_contacts_target_contact_id"
            ),
            (
                "contact_roles",
                "FK_party_roles_parties_party_id",
                "FK_contact_roles_contacts_contact_id"
            ),
            (
                "contact_lookup_search_terms",
                "FK_PartyLookupSearchTerms_parties_party_id",
                "FK_contact_lookup_search_terms_contacts_contact_id"
            ),
            // 1 Check Constraint
            (
                "contact_tenant_usages",
                "CK_party_tenant_usages_used_nonnegative",
                "CK_contact_tenant_usages_used_nonnegative"
            ),
        ];

        private static readonly (string TableNew, string OldName, string NewName)[] IndexRenames =
        [
            (
                "inbox_messages",
                "IX_partykernel_InboxMessages_ProcessedOn",
                "IX_contacts_InboxMessages_ProcessedOn"
            ),
            (
                "outbox_messages",
                "IX_partykernel_OutboxMessages_ProcessedOn",
                "IX_contacts_OutboxMessages_ProcessedOn"
            ),
            ("contact_points", "IX_contact_points_party_id", "IX_contact_points_contact_id"),
            (
                "merge_candidates",
                "IX_merge_candidates_duplicate_party_id",
                "IX_merge_candidates_duplicate_contact_id"
            ),
            (
                "merge_candidates",
                "IX_merge_candidates_primary_party_id",
                "IX_merge_candidates_primary_contact_id"
            ),
            ("contacts", "IX_parties_tenant_id", "IX_contacts_tenant_id"),
            (
                "organization_profiles",
                "IX_party_organizations_party_id",
                "IX_organization_profiles_contact_id"
            ),
            (
                "organization_profiles",
                "IX_party_organizations_tenant_id",
                "IX_organization_profiles_tenant_id"
            ),
            (
                "organization_profile_create_receipts",
                "IX_party_organization_create_receipts_party_id",
                "IX_organization_profile_create_receipts_contact_id"
            ),
            (
                "organization_profile_create_receipts",
                "IX_party_organization_create_receipts_tenant_id_key_hash",
                "IX_organization_profile_create_receipts_tenant_id_key_hash"
            ),
            ("person_profiles", "IX_party_people_party_id", "IX_person_profiles_contact_id"),
            ("person_profiles", "IX_party_people_tenant_id", "IX_person_profiles_tenant_id"),
            (
                "person_profile_create_receipts",
                "IX_party_person_create_receipts_party_id",
                "IX_person_profile_create_receipts_contact_id"
            ),
            (
                "person_profile_create_receipts",
                "IX_party_person_create_receipts_tenant_id_key_hash",
                "IX_person_profile_create_receipts_tenant_id_key_hash"
            ),
            (
                "contact_relationships",
                "IX_party_relationships_source_party_id",
                "IX_contact_relationships_source_contact_id"
            ),
            (
                "contact_relationships",
                "IX_party_relationships_target_party_id",
                "IX_contact_relationships_target_contact_id"
            ),
            (
                "contact_relationships",
                "IX_party_relationships_tenant_id",
                "IX_contact_relationships_tenant_id"
            ),
            ("contact_roles", "IX_party_roles_party_id", "IX_contact_roles_contact_id"),
            ("contact_roles", "IX_party_roles_tenant_id", "IX_contact_roles_tenant_id"),
            (
                "contact_tenant_usages",
                "IX_party_tenant_usages_tenant_id",
                "IX_contact_tenant_usages_tenant_id"
            ),
            (
                "contact_lookup_search_terms",
                "IX_PartyLookupSearchTerms_tenant_id_party_type_profile_version~",
                "IX_contact_lookup_search_terms_tenant_id_contact_type_profile_~"
            ),
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                throw new System.NotSupportedException("This migration requires PostgreSQL.");
            }

            // Do not drop empty "partykernel" schema here; defer post-soak per D-DROP-SCHEMA.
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

            foreach (var (tableNew, oldName, newName) in ConstraintRenames)
            {
                migrationBuilder.Sql(
                    $"""ALTER TABLE "contacts"."{tableNew}" RENAME CONSTRAINT "{oldName}" TO "{newName}";"""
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
            if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                throw new System.NotSupportedException("This migration requires PostgreSQL.");
            }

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

            for (var i = ConstraintRenames.Length - 1; i >= 0; i--)
            {
                var (tableNew, oldName, newName) = ConstraintRenames[i];
                migrationBuilder.Sql(
                    $"""ALTER TABLE "contacts"."{tableNew}" RENAME CONSTRAINT "{newName}" TO "{oldName}";"""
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
    }
}
