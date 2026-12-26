using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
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

        private static string Exact(string column, string key) =>
            $"NLSSORT({column}, 'NLS_SORT=BINARY') = NLSSORT('{key}', 'NLS_SORT=BINARY')";

        private static string Reserved(string column, string source, string target)
        {
            var normalized = $"LOWER(REGEXP_REPLACE({column}, '^[[:space:]]+|[[:space:]]+$', ''))";
            return $"({normalized} = LOWER('{target}') OR ({normalized} = LOWER('{source}') AND NOT ({Exact(column, source)})))";
        }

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
            if (migrationBuilder.ActiveProvider != "Oracle.EntityFrameworkCore")
            {
                throw new System.NotSupportedException("This key migration requires Oracle.");
            }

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
                    WHERE OBJECT_OWNER = 'ENTITLEMENTS'
                      AND OBJECT_NAME IN ('FEATURES', 'QUOTA_COUNTERS', 'quota_reservation_leases')
                      AND NOT EXISTS (SELECT 1 FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY');
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'Entitlements key migration requires complete row visibility');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM "ENTITLEMENTS"."FEATURES"
                    WHERE {Reserved("\"NAME\"", sourceModule + ".Access", targetModule + ".Access")}
                       OR ({Exact("\"NAME\"", sourceModule + ".Access")} AND ("MODULE" IS NULL OR NOT ({Exact("\"MODULE\"", sourceModule)})))
                       OR {Reserved("\"NAME\"", sourceModule + ".Enabled", targetModule + ".Enabled")}
                       OR ({Exact("\"NAME\"", sourceModule + ".Enabled")} AND ("MODULE" IS NULL OR NOT ({Exact("\"MODULE\"", sourceModule)})))
                       OR {Reserved("\"NAME\"", sourceMaxFeature, targetMaxFeature)}
                       OR ({Exact("\"NAME\"", sourceMaxFeature)} AND ("MODULE" IS NULL OR NOT ({Exact("\"MODULE\"", sourceModule)})))
                       OR {Reserved("\"NAME\"", sourceModule + ".DataImport", targetModule + ".DataImport")}
                       OR ({Exact("\"NAME\"", sourceModule + ".DataImport")} AND ("MODULE" IS NULL OR NOT ({Exact("\"MODULE\"", sourceModule)})));
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in ENTITLEMENTS.FEATURES');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM "ENTITLEMENTS"."QUOTA_COUNTERS"
                    WHERE {Reserved("\"RESOURCE_TYPE\"", sourceQuota, targetQuota)};
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in ENTITLEMENTS.QUOTA_COUNTERS');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM "ENTITLEMENTS"."quota_reservation_leases"
                    WHERE {Reserved("\"RESOURCE_TYPE\"", sourceQuota, targetQuota)};
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in ENTITLEMENTS.quota_reservation_leases');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM (
                        SELECT "TENANT_ID"
                        FROM (
                            SELECT "TENANT_ID", "RESOURCE_TYPE", 1 AS is_counter FROM "ENTITLEMENTS"."QUOTA_COUNTERS"
                            UNION ALL
                            SELECT "TENANT_ID", "RESOURCE_TYPE", 0 FROM "ENTITLEMENTS"."quota_reservation_leases"
                        ) ownership
                        WHERE "RESOURCE_TYPE" IN ('{sourceQuota}', '{targetQuota}')
                        GROUP BY "TENANT_ID"
                        HAVING "TENANT_ID" IS NULL OR COUNT(DISTINCT "RESOURCE_TYPE") > 1 OR SUM(is_counter) > 1
                    );
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20003, 'Ambiguous quota counter or lease ownership for Contacts');
                    END IF;

                    UPDATE "ENTITLEMENTS"."FEATURES" SET "NAME" = '{targetModule}.Access', "MODULE" = '{targetModule}' WHERE {Exact("\"NAME\"", sourceModule + ".Access")};
                    UPDATE "ENTITLEMENTS"."FEATURES" SET "NAME" = '{targetModule}.Enabled', "MODULE" = '{targetModule}' WHERE {Exact("\"NAME\"", sourceModule + ".Enabled")};
                    UPDATE "ENTITLEMENTS"."FEATURES" SET "NAME" = '{targetMaxFeature}', "MODULE" = '{targetModule}' WHERE {Exact("\"NAME\"", sourceMaxFeature)};
                    UPDATE "ENTITLEMENTS"."FEATURES" SET "NAME" = '{targetModule}.DataImport', "MODULE" = '{targetModule}' WHERE {Exact("\"NAME\"", sourceModule + ".DataImport")};
                    UPDATE "ENTITLEMENTS"."QUOTA_COUNTERS" SET "RESOURCE_TYPE" = '{targetQuota}' WHERE {Exact("\"RESOURCE_TYPE\"", sourceQuota)};
                    UPDATE "ENTITLEMENTS"."quota_reservation_leases" SET "RESOURCE_TYPE" = '{targetQuota}' WHERE {Exact("\"RESOURCE_TYPE\"", sourceQuota)};
                END;
                """
            );
        }
    }
}
