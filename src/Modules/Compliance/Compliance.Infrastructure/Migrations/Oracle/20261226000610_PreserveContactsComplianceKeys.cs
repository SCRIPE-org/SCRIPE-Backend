using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.Oracle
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

        private static string Exact(string column, string valueExpr) =>
            $"NLSSORT({column}, 'NLS_SORT=BINARY') = NLSSORT({valueExpr}, 'NLS_SORT=BINARY')";

        private static void Move(
            MigrationBuilder migrationBuilder,
            string sourceModule,
            string targetModule,
            bool reverse
        )
        {
            if (migrationBuilder.ActiveProvider != "Oracle.EntityFrameworkCore")
            {
                throw new System.NotSupportedException("This migration requires Oracle.");
            }

            var pairs = reverse
                ? new (string Src, string Dst)[]
                {
                    ("Contact", "Party"),
                    ("PersonProfile", "PartyPerson"),
                    ("OrganizationProfile", "PartyOrganization"),
                    ("ContactRole", "PartyRole"),
                    ("ContactRelationship", "PartyRelationship"),
                    ("ContactMergeCandidate", "MergeCandidate"),
                    ("ContactTenantUsage", "PartyTenantUsage"),
                    ("ContactPoint", "ContactPoint"),
                }
                : new (string Src, string Dst)[]
                {
                    ("Party", "Contact"),
                    ("PartyPerson", "PersonProfile"),
                    ("PartyOrganization", "OrganizationProfile"),
                    ("PartyRole", "ContactRole"),
                    ("PartyRelationship", "ContactRelationship"),
                    ("MergeCandidate", "ContactMergeCandidate"),
                    ("PartyTenantUsage", "ContactTenantUsage"),
                    ("ContactPoint", "ContactPoint"),
                };

            var initEntries = string.Join(
                "\n                    ",
                System.Linq.Enumerable.Select(
                    pairs,
                    (p, idx) => $"v_map({idx + 1}).src := '{p.Src}'; v_map({idx + 1}).dst := '{p.Dst}';"
                )
            );
            var inSrcEntities = string.Join(
                ", ",
                System.Linq.Enumerable.Select(pairs, p => $"'{p.Src}'")
            );

            migrationBuilder.Sql(
                $"""
                DECLARE
                    TYPE entity_rec IS RECORD (src VARCHAR2(200), dst VARCHAR2(200));
                    TYPE entity_tab IS TABLE OF entity_rec INDEX BY PLS_INTEGER;
                    v_map entity_tab;
                    v_src VARCHAR2(200);
                    v_dst VARCHAR2(200);
                    session_checks NUMBER;
                    n NUMBER;
                BEGIN
                    SELECT COUNT(*) INTO session_checks FROM NLS_SESSION_PARAMETERS
                    WHERE PARAMETER IN ('NLS_COMP', 'NLS_SORT') AND VALUE = 'BINARY';
                    IF session_checks <> 2 THEN
                        RAISE_APPLICATION_ERROR(-20009, 'Binary comparisons required for exact migration keys');
                    END IF;
                    SELECT COUNT(*) INTO session_checks FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY';
                    IF session_checks = 0 AND SYS_CONTEXT('USERENV', 'SESSION_USER') <> 'COMPLIANCE' THEN
                        RAISE_APPLICATION_ERROR(-20010, 'Require schema owner or full row visibility');
                    END IF;

                    LOCK TABLE "COMPLIANCE"."DATA_INVENTORY_ITEMS" IN EXCLUSIVE MODE;
                    LOCK TABLE "COMPLIANCE"."DSR_MODULE_EXECUTIONS" IN EXCLUSIVE MODE;
                    -- Check all VPD policies (including disabled ones) so nothing hides rows without EXEMPT ACCESS POLICY.
                    SELECT COUNT(*) INTO n FROM ALL_POLICIES
                    WHERE OBJECT_OWNER = 'COMPLIANCE'
                      AND OBJECT_NAME IN ('DATA_INVENTORY_ITEMS', 'DSR_MODULE_EXECUTIONS')
                      AND NOT EXISTS (SELECT 1 FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY');
                    IF n > 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'Compliance key migration requires complete row visibility');
                    END IF;

                    {initEntries}

                    SELECT COUNT(*) INTO n FROM "COMPLIANCE"."DATA_INVENTORY_ITEMS"
                    WHERE LOWER(REGEXP_REPLACE("MODULE_NAME", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{targetModule}')
                       OR (LOWER(REGEXP_REPLACE("MODULE_NAME", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{sourceModule}')
                           AND (NOT ({Exact("\"MODULE_NAME\"", $"'{sourceModule}'")})
                                OR "ENTITY_NAME" NOT IN ({inSrcEntities})));
                    IF n > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or unmapped entity in COMPLIANCE.DATA_INVENTORY_ITEMS');
                    END IF;

                    SELECT COUNT(*) INTO n FROM (
                        SELECT 1 FROM "COMPLIANCE"."DATA_INVENTORY_ITEMS"
                        WHERE {Exact("\"MODULE_NAME\"", $"'{sourceModule}'")}
                        GROUP BY "TENANT_ID", "ENTITY_NAME", "FIELD_NAME" HAVING COUNT(*) > 1
                    );
                    IF n > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Duplicate contacts inventory entry within tenant');
                    END IF;

                    SELECT COUNT(*) INTO n FROM "COMPLIANCE"."DSR_MODULE_EXECUTIONS"
                    WHERE LOWER(REGEXP_REPLACE("MODULE_NAME", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{targetModule}')
                       OR (LOWER(REGEXP_REPLACE("MODULE_NAME", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{sourceModule}')
                           AND NOT ({Exact("\"MODULE_NAME\"", $"'{sourceModule}'")})) ;
                    IF n > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or noncanonical source in COMPLIANCE.DSR_MODULE_EXECUTIONS');
                    END IF;

                    FOR i IN 1 .. v_map.COUNT LOOP
                        v_src := v_map(i).src;
                        v_dst := v_map(i).dst;
                        UPDATE "COMPLIANCE"."DATA_INVENTORY_ITEMS"
                        SET "MODULE_NAME" = '{targetModule}',
                            "ENTITY_NAME" = v_dst
                        WHERE {Exact("\"MODULE_NAME\"", $"'{sourceModule}'")}
                          AND {Exact("\"ENTITY_NAME\"", "v_src")};
                    END LOOP;

                    UPDATE "COMPLIANCE"."DSR_MODULE_EXECUTIONS"
                    SET "MODULE_NAME" = '{targetModule}'
                    WHERE {Exact("\"MODULE_NAME\"", $"'{sourceModule}'")};
                END;
                """
            );
        }
    }
}
