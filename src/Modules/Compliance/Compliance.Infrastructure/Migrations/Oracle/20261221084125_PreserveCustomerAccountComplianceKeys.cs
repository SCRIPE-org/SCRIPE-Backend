using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Compliance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountComplianceKeys : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "User", "CustomerAccount");

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            Move(migrationBuilder, "CustomerAccount", "User");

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
                    IF session_checks = 0 AND SYS_CONTEXT('USERENV', 'SESSION_USER') <> 'COMPLIANCE' THEN
                        RAISE_APPLICATION_ERROR(-20010, 'Require schema owner or full row visibility');
                    END IF;

                    LOCK TABLE "COMPLIANCE"."DATA_INVENTORY_ITEMS" IN EXCLUSIVE MODE;
                    SELECT COUNT(*) INTO n FROM ALL_POLICIES
                    WHERE OBJECT_OWNER = 'COMPLIANCE' AND OBJECT_NAME IN ('DATA_INVENTORY_ITEMS')
                      AND ENABLE = 'YES'
                      AND NOT EXISTS (SELECT 1 FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY');
                    IF n > 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'Require full row visibility and binary comparisons');
                    END IF;
                    SELECT COUNT(*) INTO n FROM (
                        SELECT 1 FROM "COMPLIANCE"."DATA_INVENTORY_ITEMS"
                        WHERE LOWER(REGEXP_REPLACE("MODULE_NAME", '^[[:space:]]+|[[:space:]]+$', '')) = 'identity'
                          AND LOWER(REGEXP_REPLACE("ENTITY_NAME", '^[[:space:]]+|[[:space:]]+$', '')) IN (LOWER('{source}'), LOWER('{target}'))
                          AND LOWER(REGEXP_REPLACE("FIELD_NAME", '^[[:space:]]+|[[:space:]]+$', '')) IN ('email', 'fullname', 'passwordhash', 'phonenumber')
                          AND NOT ("MODULE_NAME" = 'Identity'
                          AND "ENTITY_NAME" = '{source}'
                          AND ("FIELD_NAME" = 'Email'
                               OR "FIELD_NAME" = 'FullName'
                               OR "FIELD_NAME" = 'PasswordHash'
                               OR "FIELD_NAME" = 'PhoneNumber'))
                    );
                    IF n > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied or noncanonical customer inventory key');
                    END IF;
                    SELECT COUNT(*) INTO n FROM (
                        SELECT 1 FROM "COMPLIANCE"."DATA_INVENTORY_ITEMS"
                        WHERE "MODULE_NAME" = 'Identity'
                          AND "ENTITY_NAME" = '{source}'
                          AND ("FIELD_NAME" = 'Email'
                               OR "FIELD_NAME" = 'FullName'
                               OR "FIELD_NAME" = 'PasswordHash'
                               OR "FIELD_NAME" = 'PhoneNumber')
                        GROUP BY "TENANT_ID", "FIELD_NAME" HAVING COUNT(*) > 1
                    );
                    IF n > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Duplicate customer inventory field within tenant');
                    END IF;
                    UPDATE "COMPLIANCE"."DATA_INVENTORY_ITEMS" SET "ENTITY_NAME" = '{target}'
                    WHERE "MODULE_NAME" = 'Identity'
                      AND "ENTITY_NAME" = '{source}'
                      AND ("FIELD_NAME" = 'Email'
                           OR "FIELD_NAME" = 'FullName'
                           OR "FIELD_NAME" = 'PasswordHash'
                           OR "FIELD_NAME" = 'PhoneNumber');
                END;
                """
            );
        }
    }
}
