using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Media.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountMediaKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "identity.user", "identity.customer-account");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "identity.customer-account", "identity.user");

        private static void Move(MigrationBuilder migrationBuilder, string source, string target)
        {
            if (migrationBuilder.ActiveProvider != "Oracle.EntityFrameworkCore")
                throw new System.NotSupportedException("This migration requires Oracle.");

            // Lock every affected table and validate all rows before changing any reference.
            migrationBuilder.Sql(
                $"""
                DECLARE
                    session_checks NUMBER;
                    n NUMBER;
                BEGIN
                    SELECT COUNT(*) INTO session_checks FROM NLS_SESSION_PARAMETERS
                    WHERE PARAMETER IN ('NLS_COMP', 'NLS_SORT') AND VALUE = 'BINARY';
                    IF session_checks <> 2 THEN
                        RAISE_APPLICATION_ERROR(-20009, 'Binary comparisons required for exact migration keys');
                    END IF;
                    SELECT COUNT(*) INTO session_checks FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY';
                    IF session_checks = 0 AND SYS_CONTEXT('USERENV', 'SESSION_USER') <> 'MEDIA' THEN
                        RAISE_APPLICATION_ERROR(-20010, 'Require schema owner or full row visibility');
                    END IF;

                    LOCK TABLE "MEDIA"."MEDIA_FILES" IN EXCLUSIVE MODE;
                    SELECT COUNT(*) INTO n FROM ALL_POLICIES
                    WHERE OBJECT_OWNER = 'MEDIA' AND OBJECT_NAME IN ('MEDIA_FILES')
                      AND ENABLE = 'YES'
                      AND NOT EXISTS (SELECT 1 FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY');
                    IF n > 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'Require full row visibility and binary comparisons');
                    END IF;
                    SELECT COUNT(*) INTO n FROM (
                        SELECT 1 FROM "MEDIA"."MEDIA_FILES"
                        WHERE LOWER(REGEXP_REPLACE("OWNER_ENTITY_TYPE_KEY", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{target}')
                           OR (LOWER(REGEXP_REPLACE("OWNER_ENTITY_TYPE_KEY", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{source}') AND NOT "OWNER_ENTITY_TYPE_KEY" = '{source}')
                           OR ("OWNER_ENTITY_TYPE_KEY" = '{source}' AND "OWNER_ENTITY_ID" IS NULL)
                    );
                    IF n > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid customer reference');
                    END IF;
                    UPDATE "MEDIA"."MEDIA_FILES" SET "OWNER_ENTITY_TYPE_KEY" = '{target}'
                    WHERE "OWNER_ENTITY_TYPE_KEY" = '{source}';
                END;
                """
            );
        }
    }
}
