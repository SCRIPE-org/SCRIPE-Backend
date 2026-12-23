using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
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

        // Oracle session collation must not turn variants into matches during the rewrite.
        private static string Exact(string column, string key) =>
            $"NLSSORT({column}, 'NLS_SORT=BINARY') = NLSSORT('{key}', 'NLS_SORT=BINARY')";

        private static string Reserved(string column, string source, string target)
        {
            var normalized = $"LOWER(REGEXP_REPLACE({column}, '^[[:space:]]+|[[:space:]]+$', ''))";
            return $"({normalized} = LOWER('{target}') OR "
                + $"({normalized} = LOWER('{source}') AND NOT ({Exact(column, source)})))";
        }

        private static void Move(
            MigrationBuilder migrationBuilder,
            string source,
            string target,
            string oldFeature,
            string newFeature
        )
        {
            if (migrationBuilder.ActiveProvider != "Oracle.EntityFrameworkCore")
            {
                throw new System.NotSupportedException("This key migration requires Oracle.");
            }

            // Legacy customer quotas also used "user". Require a vacant destination
            // in both directions, even for a tenant without an existing counter.
            migrationBuilder.Sql(
                $"""
                DECLARE
                    session_checks NUMBER;
                    conflicts NUMBER;
                BEGIN
                    SELECT COUNT(*) INTO session_checks FROM NLS_SESSION_PARAMETERS
                    WHERE PARAMETER IN ('NLS_COMP', 'NLS_SORT') AND VALUE = 'BINARY';
                    IF session_checks <> 2 THEN
                        RAISE_APPLICATION_ERROR(-20009, 'Binary comparisons required for exact migration keys');
                    END IF;
                    SELECT COUNT(*) INTO session_checks FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY';
                    IF session_checks = 0 AND SYS_CONTEXT('USERENV', 'SESSION_USER') <> 'ENTITLEMENTS' THEN
                        RAISE_APPLICATION_ERROR(-20010, 'Require schema owner or full row visibility');
                    END IF;

                    LOCK TABLE "ENTITLEMENTS"."FEATURES" IN EXCLUSIVE MODE;
                    LOCK TABLE "ENTITLEMENTS"."QUOTA_COUNTERS" IN EXCLUSIVE MODE;
                    LOCK TABLE "ENTITLEMENTS"."quota_reservation_leases" IN EXCLUSIVE MODE;
                    SELECT COUNT(*) INTO conflicts FROM ALL_POLICIES
                    WHERE OBJECT_OWNER = 'ENTITLEMENTS' AND ENABLE = 'YES'
                      AND OBJECT_NAME IN ('FEATURES', 'QUOTA_COUNTERS', 'quota_reservation_leases');
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'Entitlements key migration requires complete row visibility');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM "ENTITLEMENTS"."FEATURES"
                    WHERE {Reserved("\"NAME\"", oldFeature + ".Enabled", newFeature + ".Enabled")}
                       OR ({Exact(
                    "\"NAME\"",
                    oldFeature + ".Enabled"
                )} AND ("MODULE" IS NULL OR NOT ({Exact("\"MODULE\"", "Identity")})))
                       OR {Reserved(
                    "\"NAME\"",
                    oldFeature + ".MaxPerTenant",
                    newFeature + ".MaxPerTenant"
                )}
                       OR ({Exact(
                    "\"NAME\"",
                    oldFeature + ".MaxPerTenant"
                )} AND ("MODULE" IS NULL OR NOT ({Exact("\"MODULE\"", "Identity")})))
                       OR {Reserved(
                    "\"NAME\"",
                    oldFeature + ".Transfer.Enabled",
                    newFeature + ".Transfer.Enabled"
                )}
                       OR ({Exact(
                    "\"NAME\"",
                    oldFeature + ".Transfer.Enabled"
                )} AND ("MODULE" IS NULL OR NOT ({Exact("\"MODULE\"", "Identity")})))
                       OR {Reserved(
                    "\"NAME\"",
                    oldFeature + ".ResetPassword.Enabled",
                    newFeature + ".ResetPassword.Enabled"
                )}
                       OR ({Exact(
                    "\"NAME\"",
                    oldFeature + ".ResetPassword.Enabled"
                )} AND ("MODULE" IS NULL OR NOT ({Exact("\"MODULE\"", "Identity")})));
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in entitlements.features');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM "ENTITLEMENTS"."QUOTA_COUNTERS"
                    WHERE {Reserved("\"RESOURCE_TYPE\"", source, target)};
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in entitlements.quota_counters');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM "ENTITLEMENTS"."quota_reservation_leases"
                    WHERE {Reserved("\"RESOURCE_TYPE\"", source, target)};
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in entitlements.quota_reservation_leases');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM (
                        SELECT "TENANT_ID"
                        FROM (
                            SELECT "TENANT_ID", "RESOURCE_TYPE", 1 AS is_counter FROM "ENTITLEMENTS"."QUOTA_COUNTERS"
                            UNION ALL
                            SELECT "TENANT_ID", "RESOURCE_TYPE", 0 FROM "ENTITLEMENTS"."quota_reservation_leases"
                        ) ownership
                        WHERE "RESOURCE_TYPE" IN ('{source}', '{target}')
                        GROUP BY "TENANT_ID"
                        HAVING "TENANT_ID" IS NULL OR COUNT(DISTINCT "RESOURCE_TYPE") > 1 OR SUM(is_counter) > 1
                    );
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20003, 'Ambiguous quota counter or lease ownership');
                    END IF;

                    UPDATE "ENTITLEMENTS"."FEATURES" SET "NAME" = '{newFeature}.Enabled' WHERE {Exact(
                    "\"NAME\"",
                    oldFeature + ".Enabled"
                )};
                    UPDATE "ENTITLEMENTS"."FEATURES" SET "NAME" = '{newFeature}.MaxPerTenant' WHERE {Exact(
                    "\"NAME\"",
                    oldFeature + ".MaxPerTenant"
                )};
                    UPDATE "ENTITLEMENTS"."FEATURES" SET "NAME" = '{newFeature}.Transfer.Enabled' WHERE {Exact(
                    "\"NAME\"",
                    oldFeature + ".Transfer.Enabled"
                )};
                    UPDATE "ENTITLEMENTS"."FEATURES" SET "NAME" = '{newFeature}.ResetPassword.Enabled' WHERE {Exact(
                    "\"NAME\"",
                    oldFeature + ".ResetPassword.Enabled"
                )};
                    UPDATE "ENTITLEMENTS"."QUOTA_COUNTERS"
                    SET "RESOURCE_TYPE" = '{target}'
                    WHERE {Exact("\"RESOURCE_TYPE\"", source)};
                    UPDATE "ENTITLEMENTS"."quota_reservation_leases"
                    SET "RESOURCE_TYPE" = '{target}'
                    WHERE {Exact("\"RESOURCE_TYPE\"", source)};
                END;
                """
            );
        }
    }
}
