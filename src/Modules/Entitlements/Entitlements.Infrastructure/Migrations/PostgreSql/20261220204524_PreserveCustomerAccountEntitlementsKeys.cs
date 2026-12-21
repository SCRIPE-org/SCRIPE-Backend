using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountEntitlementsKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(
                migrationBuilder,
                "user",
                "customer_account",
                "Identity.Users",
                "Identity.CustomerAccounts"
            );

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(
                migrationBuilder,
                "customer_account",
                "user",
                "Identity.CustomerAccounts",
                "Identity.Users"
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

            // Reserve the entire destination namespace before moving any rows. Otherwise
            // a reverse migration could silently reassign unrelated pre-existing values.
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
                        WHERE lower(btrim(name, E' \t\r\n')) = lower('{newFeature}.Enabled')
                           OR (lower(btrim(name, E' \t\r\n')) = lower('{oldFeature}.Enabled') AND name <> '{oldFeature}.Enabled')
                           OR (name = '{oldFeature}.Enabled' AND module IS DISTINCT FROM 'Identity')
                           OR lower(btrim(name, E' \t\r\n')) = lower('{newFeature}.MaxPerTenant')
                           OR (lower(btrim(name, E' \t\r\n')) = lower('{oldFeature}.MaxPerTenant') AND name <> '{oldFeature}.MaxPerTenant')
                           OR (name = '{oldFeature}.MaxPerTenant' AND module IS DISTINCT FROM 'Identity')
                           OR lower(btrim(name, E' \t\r\n')) = lower('{newFeature}.Unlock.Enabled')
                           OR (lower(btrim(name, E' \t\r\n')) = lower('{oldFeature}.Unlock.Enabled') AND name <> '{oldFeature}.Unlock.Enabled')
                           OR (name = '{oldFeature}.Unlock.Enabled' AND module IS DISTINCT FROM 'Identity')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in entitlements.features';
                    END IF;
                    IF EXISTS (
                        SELECT 1 FROM entitlements.quota_counters
                        WHERE lower(btrim(resource_type, E' \t\r\n')) = lower('{target}')
                           OR (lower(btrim(resource_type, E' \t\r\n')) = lower('{source}') AND resource_type <> '{source}')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in entitlements.quota_counters';
                    END IF;
                    IF EXISTS (
                        SELECT 1 FROM entitlements.quota_reservation_leases
                        WHERE lower(btrim(resource_type, E' \t\r\n')) = lower('{target}')
                           OR (lower(btrim(resource_type, E' \t\r\n')) = lower('{source}') AND resource_type <> '{source}')
                    ) THEN
                        RAISE EXCEPTION 'Occupied destination or invalid source in entitlements.quota_reservation_leases';
                    END IF;

                    UPDATE entitlements.features SET name = '{newFeature}.Enabled' WHERE name = '{oldFeature}.Enabled';
                    UPDATE entitlements.features SET name = '{newFeature}.MaxPerTenant' WHERE name = '{oldFeature}.MaxPerTenant';
                    UPDATE entitlements.features SET name = '{newFeature}.Unlock.Enabled' WHERE name = '{oldFeature}.Unlock.Enabled';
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
