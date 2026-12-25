using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PreserveContactsComplianceKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "PartyKernel", "Contacts", reverse: false);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "Contacts", "PartyKernel", reverse: true);

        private static void Move(
            MigrationBuilder migrationBuilder,
            string sourceModule,
            string targetModule,
            bool reverse
        )
        {
            if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                throw new System.NotSupportedException("This key migration requires PostgreSQL.");
            }

            var entityMapSql = reverse
                ? """
                  ARRAY[
                      ARRAY['Contact', 'Party'],
                      ARRAY['PersonProfile', 'PartyPerson'],
                      ARRAY['OrganizationProfile', 'PartyOrganization'],
                      ARRAY['ContactRole', 'PartyRole'],
                      ARRAY['ContactRelationship', 'PartyRelationship'],
                      ARRAY['ContactMergeCandidate', 'MergeCandidate'],
                      ARRAY['ContactTenantUsage', 'PartyTenantUsage'],
                      ARRAY['ContactPoint', 'ContactPoint']
                  ]
                  """
                : """
                  ARRAY[
                      ARRAY['Party', 'Contact'],
                      ARRAY['PartyPerson', 'PersonProfile'],
                      ARRAY['PartyOrganization', 'OrganizationProfile'],
                      ARRAY['PartyRole', 'ContactRole'],
                      ARRAY['PartyRelationship', 'ContactRelationship'],
                      ARRAY['MergeCandidate', 'ContactMergeCandidate'],
                      ARRAY['PartyTenantUsage', 'ContactTenantUsage'],
                      ARRAY['ContactPoint', 'ContactPoint']
                  ]
                  """;

            migrationBuilder.Sql(
                $"""
                LOCK TABLE compliance.data_inventory_items, compliance.dsr_module_executions IN SHARE ROW EXCLUSIVE MODE;
                DO $contacts_compliance$
                DECLARE
                    entity_map CONSTANT text[][] := {entityMapSql};
                    allowed_entities text[];
                    i int;
                BEGIN
                    IF row_security_active('compliance.data_inventory_items')
                       OR row_security_active('compliance.dsr_module_executions') THEN
                        RAISE EXCEPTION 'Compliance key migration requires complete row visibility';
                    END IF;

                    allowed_entities := ARRAY(SELECT entity_map[g][1] FROM generate_subscripts(entity_map, 1) AS g);

                    -- Include archived rows; the unique index covers archived tenant entries.
                    IF EXISTS (
                        SELECT 1 FROM compliance.data_inventory_items
                        WHERE lower(btrim(module_name, E' \t\r\n\f' || chr(11))) = lower('{targetModule}')
                           OR (lower(btrim(module_name, E' \t\r\n\f' || chr(11))) = lower('{sourceModule}')
                               AND (module_name <> '{sourceModule}' OR entity_name <> ALL(allowed_entities)))
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or unmapped entity in compliance.data_inventory_items';
                    END IF;

                    -- PostgreSQL unique indexes permit repeated NULL tenants. Never merge those IDs.
                    IF EXISTS (
                        SELECT 1 FROM compliance.data_inventory_items
                        WHERE module_name = '{sourceModule}'
                        GROUP BY tenant_id, entity_name, field_name HAVING count(*) > 1
                    ) THEN
                        RAISE EXCEPTION 'Duplicate contacts inventory entry within tenant';
                    END IF;

                    IF EXISTS (
                        SELECT 1 FROM compliance.dsr_module_executions
                        WHERE lower(btrim(module_name, E' \t\r\n\f' || chr(11))) = lower('{targetModule}')
                           OR (lower(btrim(module_name, E' \t\r\n\f' || chr(11))) = lower('{sourceModule}')
                               AND module_name <> '{sourceModule}')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or noncanonical source in compliance.dsr_module_executions';
                    END IF;

                    FOR i IN 1 .. array_length(entity_map, 1) LOOP
                        UPDATE compliance.data_inventory_items
                        SET module_name = '{targetModule}',
                            entity_name = entity_map[i][2]
                        WHERE module_name = '{sourceModule}'
                          AND entity_name = entity_map[i][1];
                    END LOOP;

                    UPDATE compliance.dsr_module_executions
                    SET module_name = '{targetModule}'
                    WHERE module_name = '{sourceModule}';
                END;
                $contacts_compliance$;
                """
            );
        }
    }
}
