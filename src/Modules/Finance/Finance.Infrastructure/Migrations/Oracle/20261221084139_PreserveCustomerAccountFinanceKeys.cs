using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class PreserveCustomerAccountFinanceKeys : Migration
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
                    IF session_checks = 0 AND SYS_CONTEXT('USERENV', 'SESSION_USER') <> 'FINANCE' THEN
                        RAISE_APPLICATION_ERROR(-20010, 'Require schema owner or full row visibility');
                    END IF;

                    LOCK TABLE "FINANCE"."CUSTOMER_INVOICES" IN EXCLUSIVE MODE;
                    LOCK TABLE "FINANCE"."CUSTOMER_INVOICE_LINES" IN EXCLUSIVE MODE;
                    LOCK TABLE "FINANCE"."RECORDED_PAYMENTS" IN EXCLUSIVE MODE;
                    SELECT COUNT(*) INTO n FROM ALL_POLICIES
                    WHERE OBJECT_OWNER = 'FINANCE' AND OBJECT_NAME IN ('CUSTOMER_INVOICES', 'CUSTOMER_INVOICE_LINES', 'RECORDED_PAYMENTS')
                      AND ENABLE = 'YES'
                      AND NOT EXISTS (SELECT 1 FROM SESSION_PRIVS WHERE PRIVILEGE = 'EXEMPT ACCESS POLICY');
                    IF n > 0 THEN
                        RAISE_APPLICATION_ERROR(-20001, 'Require full row visibility and binary comparisons');
                    END IF;
                    SELECT COUNT(*) INTO n FROM (
                        SELECT 1 FROM "FINANCE"."CUSTOMER_INVOICES"
                        WHERE LOWER(REGEXP_REPLACE("SOURCE_ENTITY_TYPE_KEY", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{target}')
                           OR (LOWER(REGEXP_REPLACE("SOURCE_ENTITY_TYPE_KEY", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{source}') AND NOT "SOURCE_ENTITY_TYPE_KEY" = '{source}')
                    );
                    IF n > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid customer reference');
                    END IF;
                    SELECT COUNT(*) INTO n FROM (
                        SELECT 1 FROM "FINANCE"."CUSTOMER_INVOICE_LINES"
                        WHERE LOWER(REGEXP_REPLACE("SOURCE_ENTITY_TYPE_KEY", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{target}')
                           OR (LOWER(REGEXP_REPLACE("SOURCE_ENTITY_TYPE_KEY", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{source}') AND NOT "SOURCE_ENTITY_TYPE_KEY" = '{source}')
                    );
                    IF n > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid customer reference');
                    END IF;
                    SELECT COUNT(*) INTO n FROM (
                        SELECT 1 FROM "FINANCE"."RECORDED_PAYMENTS"
                        WHERE LOWER(REGEXP_REPLACE("SOURCE_ENTITY_TYPE_KEY", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{target}')
                           OR (LOWER(REGEXP_REPLACE("SOURCE_ENTITY_TYPE_KEY", '^[[:space:]]+|[[:space:]]+$', '')) = LOWER('{source}') AND NOT "SOURCE_ENTITY_TYPE_KEY" = '{source}')
                    );
                    IF n > 0 THEN
                        RAISE_APPLICATION_ERROR(-20002, 'Occupied destination or invalid customer reference');
                    END IF;
                    UPDATE "FINANCE"."CUSTOMER_INVOICES" SET "SOURCE_ENTITY_TYPE_KEY" = '{target}'
                    WHERE "SOURCE_ENTITY_TYPE_KEY" = '{source}';
                    UPDATE "FINANCE"."CUSTOMER_INVOICE_LINES" SET "SOURCE_ENTITY_TYPE_KEY" = '{target}'
                    WHERE "SOURCE_ENTITY_TYPE_KEY" = '{source}';
                    UPDATE "FINANCE"."RECORDED_PAYMENTS" SET "SOURCE_ENTITY_TYPE_KEY" = '{target}'
                    WHERE "SOURCE_ENTITY_TYPE_KEY" = '{source}';
                END;
                """
            );
        }
    }
}
