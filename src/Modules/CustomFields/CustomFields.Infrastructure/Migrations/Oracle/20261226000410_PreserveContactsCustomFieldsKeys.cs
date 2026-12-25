using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class PreserveContactsCustomFieldsKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "PartyKernel", "Contacts", reverse: false);

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "Contacts", "PartyKernel", reverse: true);

        private static string Exact(string column, string valueExpr) =>
            $"NLSSORT({column}, 'NLS_SORT=BINARY') = NLSSORT({valueExpr}, 'NLS_SORT=BINARY')";

        private static string Reserved(string column, string srcExpr, string dstExpr)
        {
            var normalized = $"LOWER(REGEXP_REPLACE({column}, '^[[:space:]]+|[[:space:]]+$', ''))";
            return $"({normalized} = LOWER({dstExpr}) OR "
                + $"({normalized} = LOWER({srcExpr}) AND NOT ({Exact(column, srcExpr)})))";
        }

        private static void Move(
            MigrationBuilder migrationBuilder,
            string sourceModule,
            string targetModule,
            bool reverse
        )
        {
            if (migrationBuilder.ActiveProvider != "Oracle.EntityFrameworkCore")
            {
                throw new System.NotSupportedException("This key migration requires Oracle.");
            }

            var pairs = reverse
                ? new (string Src, string Dst, string OldRes, string NewRes)[]
                {
                    ("contacts.contact", "party.party", "contacts", "parties"),
                    ("contacts.person", "party.person", "person-profiles", "party-people"),
                    ("contacts.organization", "party.organization", "organization-profiles", "party-organizations"),
                    ("contacts.role", "party.role", "contact-roles", "party-roles"),
                    ("contacts.relationship", "party.relationship", "contact-relationships", "party-relationships"),
                    ("contacts.contact-point", "party.contact-point", "contact-points", "contact-points"),
                    ("contacts.merge-candidate", "party.merge-candidate", "merge-candidates", "merge-candidates"),
                }
                : new (string Src, string Dst, string OldRes, string NewRes)[]
                {
                    ("party.party", "contacts.contact", "parties", "contacts"),
                    ("party.person", "contacts.person", "party-people", "person-profiles"),
                    ("party.organization", "contacts.organization", "party-organizations", "organization-profiles"),
                    ("party.role", "contacts.role", "party-roles", "contact-roles"),
                    ("party.relationship", "contacts.relationship", "party-relationships", "contact-relationships"),
                    ("party.contact-point", "contacts.contact-point", "contact-points", "contact-points"),
                    ("party.merge-candidate", "contacts.merge-candidate", "merge-candidates", "merge-candidates"),
                };

            var initEntries = string.Join(
                "\n                    ",
                System.Linq.Enumerable.Select(
                    pairs,
                    (p, idx) =>
                        $"v_map({idx + 1}).src := '{p.Src}'; v_map({idx + 1}).dst := '{p.Dst}'; v_map({idx + 1}).old_res := '{p.OldRes}'; v_map({idx + 1}).new_res := '{p.NewRes}';"
                )
            );
            var inSrcKeys = string.Join(
                ", ",
                System.Linq.Enumerable.Select(pairs, p => $"'{p.Src}'")
            );

            migrationBuilder.Sql(
                $"""
                DECLARE
                    TYPE key_pair_rec IS RECORD (
                        src VARCHAR2(128),
                        dst VARCHAR2(128),
                        old_res VARCHAR2(128),
                        new_res VARCHAR2(128)
                    );
                    TYPE key_pair_tab IS TABLE OF key_pair_rec INDEX BY PLS_INTEGER;
                    v_map key_pair_tab;
                    v_src VARCHAR2(128);
                    v_dst VARCHAR2(128);
                    v_old_res VARCHAR2(128);
                    v_new_res VARCHAR2(128);
                    session_checks NUMBER;
                    conflicts NUMBER;
                BEGIN
                    SELECT COUNT(*) INTO session_checks FROM NLS_SESSION_PARAMETERS
                    WHERE PARAMETER IN ('NLS_COMP', 'NLS_SORT') AND VALUE = 'BINARY';
                    IF session_checks <> 2 THEN
                        RAISE_APPLICATION_ERROR(-20009, 'Binary comparisons required for exact migration keys');
                    END IF;
                    SELECT COUNT(*) INTO session_checks FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY';
                    IF session_checks = 0 AND SYS_CONTEXT('USERENV', 'SESSION_USER') <> 'CUSTOMFIELDS' THEN
                        RAISE_APPLICATION_ERROR(-20010, 'Require schema owner or full row visibility');
                    END IF;

                    LOCK TABLE "CUSTOMFIELDS"."CUSTOM_FIELDS" IN EXCLUSIVE MODE;
                    LOCK TABLE "CUSTOMFIELDS"."CUSTOM_FIELD_VALUES" IN EXCLUSIVE MODE;
                    LOCK TABLE "CUSTOMFIELDS"."ENTITY_FIELD_VALUES" IN EXCLUSIVE MODE;
                    LOCK TABLE "CUSTOMFIELDS"."EXTENSIBLE_ENTITY_TYPES" IN EXCLUSIVE MODE;
                    LOCK TABLE "CUSTOMFIELDS"."FIELD_DEFINITIONS" IN EXCLUSIVE MODE;
                    LOCK TABLE "CUSTOMFIELDS"."FIELD_GROUPS" IN EXCLUSIVE MODE;
                    -- Check all VPD policies (including disabled ones) so nothing hides rows without EXEMPT ACCESS POLICY.
                    SELECT COUNT(*) INTO conflicts FROM ALL_POLICIES
                    WHERE OBJECT_OWNER = 'CUSTOMFIELDS'
                      AND OBJECT_NAME IN ('CUSTOM_FIELDS', 'CUSTOM_FIELD_VALUES', 'ENTITY_FIELD_VALUES', 'EXTENSIBLE_ENTITY_TYPES', 'FIELD_DEFINITIONS', 'FIELD_GROUPS')
                      AND NOT EXISTS (SELECT 1 FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY');
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'CustomFields key migration requires complete row visibility');
                    END IF;

                    {initEntries}

                    FOR i IN 1 .. v_map.COUNT LOOP
                        v_src := v_map(i).src;
                        v_dst := v_map(i).dst;
                        v_old_res := v_map(i).old_res;
                        v_new_res := v_map(i).new_res;

                        SELECT COUNT(*) INTO conflicts FROM "CUSTOMFIELDS"."CUSTOM_FIELDS"
                        WHERE {Reserved("\"ENTITY_TYPE_KEY\"", "v_src", "v_dst")}
                           OR {Reserved("\"REFERENCE_TARGET_ENTITY_TYPE_KEY\"", "v_src", "v_dst")};
                        IF conflicts > 0 THEN
                            RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in CUSTOMFIELDS.CUSTOM_FIELDS');
                        END IF;

                        SELECT COUNT(*) INTO conflicts FROM "CUSTOMFIELDS"."CUSTOM_FIELD_VALUES"
                        WHERE {Reserved("\"ENTITY_TYPE_KEY\"", "v_src", "v_dst")}
                           OR {Reserved("\"VALUE_TARGET_ENTITY_TYPE_KEY\"", "v_src", "v_dst")}
                           OR ({Exact("\"ENTITY_TYPE_KEY\"", "v_src")} AND "OWNER_ENTITY_ID" IS NULL)
                           OR ({Exact("\"VALUE_TARGET_ENTITY_TYPE_KEY\"", "v_src")} AND "VALUE_TARGET_ENTITY_ID" IS NULL);
                        IF conflicts > 0 THEN
                            RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in CUSTOMFIELDS.CUSTOM_FIELD_VALUES');
                        END IF;

                        SELECT COUNT(*) INTO conflicts FROM "CUSTOMFIELDS"."ENTITY_FIELD_VALUES"
                        WHERE {Reserved("\"ENTITY_TYPE_KEY\"", "v_src", "v_dst")}
                           OR {Reserved("\"VALUE_TARGET_ENTITY_TYPE_KEY\"", "v_src", "v_dst")}
                           OR ({Exact("\"ENTITY_TYPE_KEY\"", "v_src")} AND "OWNER_ENTITY_ID" IS NULL)
                           OR ({Exact("\"VALUE_TARGET_ENTITY_TYPE_KEY\"", "v_src")} AND "VALUE_TARGET_ENTITY_ID" IS NULL);
                        IF conflicts > 0 THEN
                            RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in CUSTOMFIELDS.ENTITY_FIELD_VALUES');
                        END IF;

                        SELECT COUNT(*) INTO conflicts FROM "CUSTOMFIELDS"."EXTENSIBLE_ENTITY_TYPES"
                        WHERE {Reserved("\"KEY\"", "v_src", "v_dst")}
                           OR ({Exact("\"KEY\"", "v_src")} AND (
                               "OWNING_MODULE" IS NULL OR NOT ({Exact("\"OWNING_MODULE\"", $"'{sourceModule}'")})
                               OR "PERMISSION_RESOURCE" IS NULL OR NOT ({Exact("\"PERMISSION_RESOURCE\"", "v_old_res")})
                           ))
                           OR ({Exact("\"PERMISSION_RESOURCE\"", "v_old_res")} AND ("KEY" IS NULL OR NOT ({Exact("\"KEY\"", "v_src")})))
                           OR (v_old_res <> v_new_res AND {Reserved("\"PERMISSION_RESOURCE\"", "v_old_res", "v_new_res")})
                           OR (v_old_res = v_new_res
                               AND LOWER(REGEXP_REPLACE("PERMISSION_RESOURCE", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER(v_old_res)
                               AND NOT ({Exact("\"PERMISSION_RESOURCE\"", "v_old_res")}));
                        IF conflicts > 0 THEN
                            RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in CUSTOMFIELDS.EXTENSIBLE_ENTITY_TYPES');
                        END IF;

                        SELECT COUNT(*) INTO conflicts FROM "CUSTOMFIELDS"."FIELD_DEFINITIONS"
                        WHERE {Reserved("\"ENTITY_TYPE_KEY\"", "v_src", "v_dst")};
                        IF conflicts > 0 THEN
                            RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in CUSTOMFIELDS.FIELD_DEFINITIONS');
                        END IF;

                        SELECT COUNT(*) INTO conflicts FROM "CUSTOMFIELDS"."FIELD_GROUPS"
                        WHERE {Reserved("\"ENTITY_TYPE_KEY\"", "v_src", "v_dst")};
                        IF conflicts > 0 THEN
                            RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in CUSTOMFIELDS.FIELD_GROUPS');
                        END IF;
                    END LOOP;

                    SELECT COUNT(*) INTO conflicts FROM "CUSTOMFIELDS"."EXTENSIBLE_ENTITY_TYPES"
                    WHERE LOWER(REGEXP_REPLACE("OWNING_MODULE", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{targetModule}')
                       OR (LOWER(REGEXP_REPLACE("OWNING_MODULE", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{sourceModule}')
                           AND NOT ({Exact("\"OWNING_MODULE\"", $"'{sourceModule}'")}))
                       OR ({Exact("\"OWNING_MODULE\"", $"'{sourceModule}'")} AND "KEY" NOT IN ({inSrcKeys}));
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied target OWNING_MODULE or unmapped entity in CUSTOMFIELDS.EXTENSIBLE_ENTITY_TYPES');
                    END IF;

                    FOR i IN 1 .. v_map.COUNT LOOP
                        v_src := v_map(i).src;
                        v_dst := v_map(i).dst;
                        v_old_res := v_map(i).old_res;
                        v_new_res := v_map(i).new_res;

                        UPDATE "CUSTOMFIELDS"."CUSTOM_FIELDS"
                        SET "ENTITY_TYPE_KEY" = CASE WHEN {Exact("\"ENTITY_TYPE_KEY\"", "v_src")} THEN v_dst ELSE "ENTITY_TYPE_KEY" END,
                            "REFERENCE_TARGET_ENTITY_TYPE_KEY" = CASE WHEN {Exact("\"REFERENCE_TARGET_ENTITY_TYPE_KEY\"", "v_src")} THEN v_dst ELSE "REFERENCE_TARGET_ENTITY_TYPE_KEY" END
                        WHERE {Exact("\"ENTITY_TYPE_KEY\"", "v_src")} OR {Exact("\"REFERENCE_TARGET_ENTITY_TYPE_KEY\"", "v_src")};

                        UPDATE "CUSTOMFIELDS"."CUSTOM_FIELD_VALUES"
                        SET "ENTITY_TYPE_KEY" = CASE WHEN {Exact("\"ENTITY_TYPE_KEY\"", "v_src")} THEN v_dst ELSE "ENTITY_TYPE_KEY" END,
                            "VALUE_TARGET_ENTITY_TYPE_KEY" = CASE WHEN {Exact("\"VALUE_TARGET_ENTITY_TYPE_KEY\"", "v_src")} THEN v_dst ELSE "VALUE_TARGET_ENTITY_TYPE_KEY" END
                        WHERE {Exact("\"ENTITY_TYPE_KEY\"", "v_src")} OR {Exact("\"VALUE_TARGET_ENTITY_TYPE_KEY\"", "v_src")};

                        UPDATE "CUSTOMFIELDS"."ENTITY_FIELD_VALUES"
                        SET "ENTITY_TYPE_KEY" = CASE WHEN {Exact("\"ENTITY_TYPE_KEY\"", "v_src")} THEN v_dst ELSE "ENTITY_TYPE_KEY" END,
                            "VALUE_TARGET_ENTITY_TYPE_KEY" = CASE WHEN {Exact("\"VALUE_TARGET_ENTITY_TYPE_KEY\"", "v_src")} THEN v_dst ELSE "VALUE_TARGET_ENTITY_TYPE_KEY" END
                        WHERE {Exact("\"ENTITY_TYPE_KEY\"", "v_src")} OR {Exact("\"VALUE_TARGET_ENTITY_TYPE_KEY\"", "v_src")};

                        UPDATE "CUSTOMFIELDS"."EXTENSIBLE_ENTITY_TYPES"
                        SET "KEY" = v_dst,
                            "OWNING_MODULE" = '{targetModule}',
                            "PERMISSION_RESOURCE" = v_new_res
                        WHERE {Exact("\"KEY\"", "v_src")}
                          AND {Exact("\"OWNING_MODULE\"", $"'{sourceModule}'")}
                          AND {Exact("\"PERMISSION_RESOURCE\"", "v_old_res")};

                        UPDATE "CUSTOMFIELDS"."FIELD_DEFINITIONS"
                        SET "ENTITY_TYPE_KEY" = v_dst
                        WHERE {Exact("\"ENTITY_TYPE_KEY\"", "v_src")};

                        UPDATE "CUSTOMFIELDS"."FIELD_GROUPS"
                        SET "ENTITY_TYPE_KEY" = v_dst
                        WHERE {Exact("\"ENTITY_TYPE_KEY\"", "v_src")};
                    END LOOP;
                END;
                """
            );
        }
    }
}
