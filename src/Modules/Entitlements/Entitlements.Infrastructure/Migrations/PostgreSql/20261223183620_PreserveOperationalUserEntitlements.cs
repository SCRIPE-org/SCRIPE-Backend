using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PreserveOperationalUserEntitlements : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(
                migrationBuilder,
                "admin",
                "user",
                "Identity.Admins",
                "Identity.Users"
            );

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(
                migrationBuilder,
                "user",
                "admin",
                "Identity.Users",
                "Identity.Admins"
            );

        private static void Move(
            MigrationBuilder migrationBuilder,
            string source,
            string target,
            string oldFeature,
            string newFeature
        )
        {
            if (migrationBuilder.ActiveProvider != "Npgsql.EntityFrameworkCore.PostgreSQL")
            {
                throw new System.NotSupportedException("This key migration requires PostgreSQL.");
            }

            // Legacy customer quotas also used "user". Require a vacant destination
            // in both directions, even for a tenant without an existing counter.
            migrationBuilder.Sql(
                $"""
                LOCK TABLE entitlements.features, entitlements.quota_counters, entitlements.quota_reservation_leases IN SHARE ROW EXCLUSIVE MODE;
                DO $account_keys$
                BEGIN
                    IF row_security_active('entitlements.features')
                       OR row_security_active('entitlements.quota_counters')
                       OR row_security_active('entitlements.quota_reservation_leases') THEN
                        RAISE EXCEPTION 'Entitlements key migration requires complete row visibility';
                    END IF;

                    IF EXISTS (
                        SELECT 1 FROM entitlements.features
                        WHERE lower(btrim(name, E' \t\r\n\f' || chr(11))) = lower('{newFeature}.Enabled')
                           OR (lower(btrim(name, E' \t\r\n\f' || chr(11))) = lower('{oldFeature}.Enabled') AND name <> '{oldFeature}.Enabled')
                           OR (name = '{oldFeature}.Enabled' AND module IS DISTINCT FROM 'Identity')
                           OR lower(btrim(name, E' \t\r\n\f' || chr(11))) = lower('{newFeature}.MaxPerTenant')
                           OR (lower(btrim(name, E' \t\r\n\f' || chr(11))) = lower('{oldFeature}.MaxPerTenant') AND name <> '{oldFeature}.MaxPerTenant')
                           OR (name = '{oldFeature}.MaxPerTenant' AND module IS DISTINCT FROM 'Identity')
                           OR lower(btrim(name, E' \t\r\n\f' || chr(11))) = lower('{newFeature}.Transfer.Enabled')
                           OR (lower(btrim(name, E' \t\r\n\f' || chr(11))) = lower('{oldFeature}.Transfer.Enabled') AND name <> '{oldFeature}.Transfer.Enabled')
                           OR (name = '{oldFeature}.Transfer.Enabled' AND module IS DISTINCT FROM 'Identity')
                           OR lower(btrim(name, E' \t\r\n\f' || chr(11))) = lower('{newFeature}.ResetPassword.Enabled')
                           OR (lower(btrim(name, E' \t\r\n\f' || chr(11))) = lower('{oldFeature}.ResetPassword.Enabled') AND name <> '{oldFeature}.ResetPassword.Enabled')
                           OR (name = '{oldFeature}.ResetPassword.Enabled' AND module IS DISTINCT FROM 'Identity')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in entitlements.features';
                    END IF;
                    IF EXISTS (
                        SELECT 1 FROM entitlements.quota_counters
                        WHERE lower(btrim(resource_type, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(resource_type, E' \t\r\n\f' || chr(11))) = lower('{source}') AND resource_type <> '{source}')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in entitlements.quota_counters';
                    END IF;
                    IF EXISTS (
                        SELECT 1 FROM entitlements.quota_reservation_leases
                        WHERE lower(btrim(resource_type, E' \t\r\n\f' || chr(11))) = lower('{target}')
                           OR (lower(btrim(resource_type, E' \t\r\n\f' || chr(11))) = lower('{source}') AND resource_type <> '{source}')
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
                        WHERE resource_type IN ('{source}', '{target}')
                        GROUP BY tenant_id
                        HAVING tenant_id IS NULL OR COUNT(DISTINCT resource_type) > 1 OR SUM(is_counter) > 1
                    ) THEN
                        RAISE EXCEPTION 'Ambiguous quota counter or lease ownership';
                    END IF;

                    UPDATE entitlements.features SET name = '{newFeature}.Enabled' WHERE name = '{oldFeature}.Enabled';
                    UPDATE entitlements.features SET name = '{newFeature}.MaxPerTenant' WHERE name = '{oldFeature}.MaxPerTenant';
                    UPDATE entitlements.features SET name = '{newFeature}.Transfer.Enabled' WHERE name = '{oldFeature}.Transfer.Enabled';
                    UPDATE entitlements.features SET name = '{newFeature}.ResetPassword.Enabled' WHERE name = '{oldFeature}.ResetPassword.Enabled';
                    UPDATE entitlements.quota_counters
                    SET resource_type = '{target}'
                    WHERE resource_type = '{source}';
                    UPDATE entitlements.quota_reservation_leases
                    SET resource_type = '{target}'
                    WHERE resource_type = '{source}';
                END;
                $account_keys$;
                """
            );
        }
    }
}
