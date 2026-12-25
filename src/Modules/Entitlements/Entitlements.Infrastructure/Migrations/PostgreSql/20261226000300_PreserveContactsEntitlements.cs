using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PreserveContactsEntitlements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "party", "contact", "PartyKernel", "Contacts", "PartyKernel.Parties.MaxPerTenant", "Contacts.Contacts.MaxPerTenant");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "contact", "party", "Contacts", "PartyKernel", "Contacts.Contacts.MaxPerTenant", "PartyKernel.Parties.MaxPerTenant");

        private static void Move(
            MigrationBuilder migrationBuilder,
            string sourceQuota,
            string targetQuota,
            string sourceModule,
            string targetModule,
            string sourceMaxFeature,
            string targetMaxFeature
        )
        {
            if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                throw new System.NotSupportedException("This key migration requires PostgreSQL.");
            }

            migrationBuilder.Sql(
                $"""
                LOCK TABLE entitlements.features, entitlements.quota_counters, entitlements.quota_reservation_leases IN SHARE ROW EXCLUSIVE MODE;
                DO $contacts_entitlements$
                DECLARE
                    feature_map CONSTANT text[][] := ARRAY[
                        ARRAY['{sourceModule}.Access', '{targetModule}.Access'],
                        ARRAY['{sourceModule}.Enabled', '{targetModule}.Enabled'],
                        ARRAY['{sourceMaxFeature}', '{targetMaxFeature}'],
                        ARRAY['{sourceModule}.DataImport', '{targetModule}.DataImport']
                    ];
                    i int;
                BEGIN
                    IF row_security_active('entitlements.features')
                       OR row_security_active('entitlements.quota_counters')
                       OR row_security_active('entitlements.quota_reservation_leases') THEN
                        RAISE EXCEPTION 'Entitlements key migration requires complete row visibility';
                    END IF;

                    FOR i IN 1..array_length(feature_map, 1) LOOP
                        IF EXISTS (
                            SELECT 1 FROM entitlements.features
                            WHERE lower(btrim(name, E' \t\r\n\f' || chr(11))) = lower(feature_map[i][2])
                               OR (lower(btrim(name, E' \t\r\n\f' || chr(11))) = lower(feature_map[i][1]) AND name <> feature_map[i][1])
                               OR (name = feature_map[i][1] AND module IS DISTINCT FROM '{sourceModule}')
                        ) THEN
                            RAISE EXCEPTION 'Occupied destination or invalid source in entitlements.features: %', feature_map[i][1];
                        END IF;
                    END LOOP;

                    IF EXISTS (
                        SELECT 1 FROM entitlements.quota_counters
                        WHERE lower(btrim(resource_type, E' \t\r\n\f' || chr(11))) = lower('{targetQuota}')
                           OR (lower(btrim(resource_type, E' \t\r\n\f' || chr(11))) = lower('{sourceQuota}') AND resource_type <> '{sourceQuota}')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in entitlements.quota_counters';
                    END IF;

                    IF EXISTS (
                        SELECT 1 FROM entitlements.quota_reservation_leases
                        WHERE lower(btrim(resource_type, E' \t\r\n\f' || chr(11))) = lower('{targetQuota}')
                           OR (lower(btrim(resource_type, E' \t\r\n\f' || chr(11))) = lower('{sourceQuota}') AND resource_type <> '{sourceQuota}')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in entitlements.quota_reservation_leases';
                    END IF;

                    IF EXISTS (
                        SELECT tenant_id
                        FROM (
                            SELECT tenant_id, resource_type, 1 AS is_counter FROM entitlements.quota_counters
                            UNION ALL
                            SELECT tenant_id, resource_type, 0 FROM entitlements.quota_reservation_leases
                        ) AS ownership
                        WHERE resource_type IN ('{sourceQuota}', '{targetQuota}')
                        GROUP BY tenant_id
                        HAVING tenant_id IS NULL OR COUNT(DISTINCT resource_type) > 1 OR SUM(is_counter) > 1
                    ) THEN
                        RAISE EXCEPTION 'Ambiguous quota counter or lease ownership for Contacts';
                    END IF;

                    FOR i IN 1..array_length(feature_map, 1) LOOP
                        UPDATE entitlements.features
                        SET name = feature_map[i][2],
                            module = '{targetModule}'
                        WHERE name = feature_map[i][1] AND module = '{sourceModule}';
                    END LOOP;

                    UPDATE entitlements.quota_counters
                    SET resource_type = '{targetQuota}'
                    WHERE resource_type = '{sourceQuota}';

                    UPDATE entitlements.quota_reservation_leases
                    SET resource_type = '{targetQuota}'
                    WHERE resource_type = '{sourceQuota}';
                END;
                $contacts_entitlements$;
                """
            );
        }
    }
}
