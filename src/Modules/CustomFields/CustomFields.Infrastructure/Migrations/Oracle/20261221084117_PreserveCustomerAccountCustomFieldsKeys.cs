using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CustomFields.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountCustomFieldsKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(
                migrationBuilder,
                "identity.user",
                "identity.customer-account",
                "users",
                "customer-accounts"
            );

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(
                migrationBuilder,
                "identity.customer-account",
                "identity.user",
                "customer-accounts",
                "users"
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
            string oldResource,
            string newResource
        )
        {
            if (migrationBuilder.ActiveProvider != "Oracle.EntityFrameworkCore")
            {
                throw new System.NotSupportedException("This key migration requires Oracle.");
            }

            // Reserve the entire destination namespace before moving any rows. Otherwise
            // a reverse migration could silently reassign unrelated pre-existing values.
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
                    IF session_checks = 0 AND SYS_CONTEXT('USERENV', 'SESSION_USER') <> 'CUSTOMFIELDS' THEN
                        RAISE_APPLICATION_ERROR(-20010, 'Require schema owner or full row visibility');
                    END IF;

                    LOCK TABLE "CUSTOMFIELDS"."CUSTOM_FIELDS" IN EXCLUSIVE MODE;
                    LOCK TABLE "CUSTOMFIELDS"."CUSTOM_FIELD_VALUES" IN EXCLUSIVE MODE;
                    LOCK TABLE "CUSTOMFIELDS"."ENTITY_FIELD_VALUES" IN EXCLUSIVE MODE;
                    LOCK TABLE "CUSTOMFIELDS"."EXTENSIBLE_ENTITY_TYPES" IN EXCLUSIVE MODE;
                    LOCK TABLE "CUSTOMFIELDS"."FIELD_DEFINITIONS" IN EXCLUSIVE MODE;
                    LOCK TABLE "CUSTOMFIELDS"."FIELD_GROUPS" IN EXCLUSIVE MODE;
                    SELECT COUNT(*) INTO conflicts FROM ALL_POLICIES
                    WHERE OBJECT_OWNER = 'CUSTOMFIELDS' AND ENABLE = 'YES'
                      AND OBJECT_NAME IN ('CUSTOM_FIELDS', 'CUSTOM_FIELD_VALUES', 'ENTITY_FIELD_VALUES', 'EXTENSIBLE_ENTITY_TYPES', 'FIELD_DEFINITIONS', 'FIELD_GROUPS');
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'CustomFields key migration requires complete row visibility');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM "CUSTOMFIELDS"."CUSTOM_FIELDS"
                    WHERE {Reserved("\"ENTITY_TYPE_KEY\"", source, target)}
                       OR {Reserved("\"REFERENCE_TARGET_ENTITY_TYPE_KEY\"", source, target)};
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in customfields.custom_fields');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM "CUSTOMFIELDS"."CUSTOM_FIELD_VALUES"
                    WHERE {Reserved("\"ENTITY_TYPE_KEY\"", source, target)}
                       OR {Reserved("\"VALUE_TARGET_ENTITY_TYPE_KEY\"", source, target)}
                       OR ({Exact("\"ENTITY_TYPE_KEY\"", source)} AND "OWNER_ENTITY_ID" IS NULL)
                       OR ({Exact(
                    "\"VALUE_TARGET_ENTITY_TYPE_KEY\"",
                    source
                )} AND "VALUE_TARGET_ENTITY_ID" IS NULL);
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in customfields.custom_field_values');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM "CUSTOMFIELDS"."ENTITY_FIELD_VALUES"
                    WHERE {Reserved("\"ENTITY_TYPE_KEY\"", source, target)}
                       OR {Reserved("\"VALUE_TARGET_ENTITY_TYPE_KEY\"", source, target)}
                       OR ({Exact("\"ENTITY_TYPE_KEY\"", source)} AND "OWNER_ENTITY_ID" IS NULL)
                       OR ({Exact(
                    "\"VALUE_TARGET_ENTITY_TYPE_KEY\"",
                    source
                )} AND "VALUE_TARGET_ENTITY_ID" IS NULL);
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in customfields.entity_field_values');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM "CUSTOMFIELDS"."EXTENSIBLE_ENTITY_TYPES"
                    WHERE {Reserved("\"KEY\"", source, target)}
                       OR {Reserved("\"PERMISSION_RESOURCE\"", oldResource, newResource)}
                       OR ({Exact("\"KEY\"", source)} AND (("OWNING_MODULE" IS NULL OR NOT ({Exact(
                    "\"OWNING_MODULE\"",
                    "Identity"
                )})) OR ("PERMISSION_RESOURCE" IS NULL OR NOT ({Exact(
                    "\"PERMISSION_RESOURCE\"",
                    oldResource
                )}))))
                       OR ({Exact(
                    "\"PERMISSION_RESOURCE\"",
                    oldResource
                )} AND ("KEY" IS NULL OR NOT ({Exact("\"KEY\"", source)})));
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in customfields.extensible_entity_types');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM "CUSTOMFIELDS"."FIELD_DEFINITIONS"
                    WHERE {Reserved("\"ENTITY_TYPE_KEY\"", source, target)};
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in customfields.field_definitions');
                    END IF;

                    SELECT COUNT(*) INTO conflicts FROM "CUSTOMFIELDS"."FIELD_GROUPS"
                    WHERE {Reserved("\"ENTITY_TYPE_KEY\"", source, target)};
                    IF conflicts > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid source in customfields.field_groups');
                    END IF;

                    UPDATE "CUSTOMFIELDS"."CUSTOM_FIELDS"
                    SET "ENTITY_TYPE_KEY" = CASE WHEN {Exact(
                    "\"ENTITY_TYPE_KEY\"",
                    source
                )} THEN '{target}' ELSE "ENTITY_TYPE_KEY" END,
                        "REFERENCE_TARGET_ENTITY_TYPE_KEY" = CASE WHEN {Exact(
                    "\"REFERENCE_TARGET_ENTITY_TYPE_KEY\"",
                    source
                )} THEN '{target}' ELSE "REFERENCE_TARGET_ENTITY_TYPE_KEY" END
                    WHERE {Exact("\"ENTITY_TYPE_KEY\"", source)} OR {Exact(
                    "\"REFERENCE_TARGET_ENTITY_TYPE_KEY\"",
                    source
                )};
                    UPDATE "CUSTOMFIELDS"."CUSTOM_FIELD_VALUES"
                    SET "ENTITY_TYPE_KEY" = CASE WHEN {Exact(
                    "\"ENTITY_TYPE_KEY\"",
                    source
                )} THEN '{target}' ELSE "ENTITY_TYPE_KEY" END,
                        "VALUE_TARGET_ENTITY_TYPE_KEY" = CASE WHEN {Exact(
                    "\"VALUE_TARGET_ENTITY_TYPE_KEY\"",
                    source
                )} THEN '{target}' ELSE "VALUE_TARGET_ENTITY_TYPE_KEY" END
                    WHERE {Exact("\"ENTITY_TYPE_KEY\"", source)} OR {Exact(
                    "\"VALUE_TARGET_ENTITY_TYPE_KEY\"",
                    source
                )};
                    UPDATE "CUSTOMFIELDS"."ENTITY_FIELD_VALUES"
                    SET "ENTITY_TYPE_KEY" = CASE WHEN {Exact(
                    "\"ENTITY_TYPE_KEY\"",
                    source
                )} THEN '{target}' ELSE "ENTITY_TYPE_KEY" END,
                        "VALUE_TARGET_ENTITY_TYPE_KEY" = CASE WHEN {Exact(
                    "\"VALUE_TARGET_ENTITY_TYPE_KEY\"",
                    source
                )} THEN '{target}' ELSE "VALUE_TARGET_ENTITY_TYPE_KEY" END
                    WHERE {Exact("\"ENTITY_TYPE_KEY\"", source)} OR {Exact(
                    "\"VALUE_TARGET_ENTITY_TYPE_KEY\"",
                    source
                )};
                    UPDATE "CUSTOMFIELDS"."EXTENSIBLE_ENTITY_TYPES"
                    SET "KEY" = '{target}', "PERMISSION_RESOURCE" = '{newResource}'
                    WHERE {Exact("\"KEY\"", source)} AND {Exact(
                    "\"PERMISSION_RESOURCE\"",
                    oldResource
                )};
                    UPDATE "CUSTOMFIELDS"."FIELD_DEFINITIONS"
                    SET "ENTITY_TYPE_KEY" = '{target}'
                    WHERE {Exact("\"ENTITY_TYPE_KEY\"", source)};
                    UPDATE "CUSTOMFIELDS"."FIELD_GROUPS"
                    SET "ENTITY_TYPE_KEY" = '{target}'
                    WHERE {Exact("\"ENTITY_TYPE_KEY\"", source)};
                END;
                """
            );
        }
    }
}
