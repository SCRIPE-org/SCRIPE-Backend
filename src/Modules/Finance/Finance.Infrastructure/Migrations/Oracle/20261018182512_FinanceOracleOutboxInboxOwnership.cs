using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class FinanceOracleOutboxInboxOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "FINANCE");

            migrationBuilder.RenameTable(
                name: "RECORDED_PAYMENTS",
                newName: "RECORDED_PAYMENTS",
                newSchema: "FINANCE");

            migrationBuilder.RenameTable(
                name: "PAYMENT_REFUNDS",
                newName: "PAYMENT_REFUNDS",
                newSchema: "FINANCE");

            migrationBuilder.RenameTable(
                name: "PAYMENT_RECEIPTS",
                newName: "PAYMENT_RECEIPTS",
                newSchema: "FINANCE");

            migrationBuilder.RenameTable(
                name: "PAYMENT_ALLOCATIONS",
                newName: "PAYMENT_ALLOCATIONS",
                newSchema: "FINANCE");

            migrationBuilder.RenameTable(
                name: "CUSTOMER_INVOICES",
                newName: "CUSTOMER_INVOICES",
                newSchema: "FINANCE");

            migrationBuilder.RenameTable(
                name: "CUSTOMER_INVOICE_LINES",
                newName: "CUSTOMER_INVOICE_LINES",
                newSchema: "FINANCE");

            migrationBuilder.RenameTable(
                name: "CUSTOMER_INVOICE_ADJUSTMENTS",
                newName: "CUSTOMER_INVOICE_ADJUSTMENTS",
                newSchema: "FINANCE");

            // Finance previously received these tables from Core's startup initializer.
            // Adopt compatible existing tables, or create them for a fresh module schema.
            // Oracle DDL is provider-specific here because EF CreateTable cannot express
            // conditional adoption while preserving queue rows.
            migrationBuilder.Sql("""
                DECLARE
                    v_table_count PLS_INTEGER;
                    v_shape_count PLS_INTEGER;
                    v_key_count PLS_INTEGER;
                    v_index_count PLS_INTEGER;
                BEGIN
                    SELECT COUNT(*) INTO v_table_count
                    FROM ALL_TABLES
                    WHERE OWNER = 'FINANCE' AND TABLE_NAME = 'OUTBOX_MESSAGES';

                    IF v_table_count = 0 THEN
                        EXECUTE IMMEDIATE q'~CREATE TABLE "FINANCE"."OUTBOX_MESSAGES" (
                            "ID" RAW(16) NOT NULL,
                            "TYPE" VARCHAR2(500) NOT NULL,
                            "CONTENT" CLOB NOT NULL,
                            "OCCURRED_ON" TIMESTAMP NOT NULL,
                            "PROCESSED_ON" TIMESTAMP NULL,
                            "RETRY_COUNT" NUMBER(10) DEFAULT 0 NOT NULL,
                            "ERROR" CLOB NULL,
                            CONSTRAINT "PK_FINANCE_OUTBOX_MESSAGES" PRIMARY KEY ("ID")
                        )~';
                    ELSE
                        SELECT COUNT(*) INTO v_shape_count
                        FROM ALL_TAB_COLUMNS
                        WHERE OWNER = 'FINANCE' AND TABLE_NAME = 'OUTBOX_MESSAGES'
                          AND (
                            (COLUMN_NAME = 'ID' AND DATA_TYPE = 'RAW' AND DATA_LENGTH = 16 AND NULLABLE = 'N') OR
                            (COLUMN_NAME = 'TYPE' AND DATA_TYPE = 'VARCHAR2' AND CHAR_LENGTH = 500 AND NULLABLE = 'N') OR
                            (COLUMN_NAME = 'CONTENT' AND DATA_TYPE = 'CLOB' AND NULLABLE = 'N') OR
                            (COLUMN_NAME = 'OCCURRED_ON' AND DATA_TYPE LIKE 'TIMESTAMP%' AND NULLABLE = 'N') OR
                            (COLUMN_NAME = 'PROCESSED_ON' AND DATA_TYPE LIKE 'TIMESTAMP%' AND NULLABLE = 'Y') OR
                            (COLUMN_NAME = 'RETRY_COUNT' AND DATA_TYPE = 'NUMBER' AND DATA_PRECISION = 10 AND NVL(DATA_SCALE, 0) = 0 AND NULLABLE = 'N') OR
                            (COLUMN_NAME = 'ERROR' AND DATA_TYPE = 'CLOB' AND NULLABLE = 'Y')
                          );
                        IF v_shape_count <> 7 THEN
                            RAISE_APPLICATION_ERROR(-20001, 'Finance OUTBOX_MESSAGES has an incompatible schema; queue rows were not changed.');
                        END IF;

                        SELECT COUNT(*) INTO v_key_count
                        FROM (
                            SELECT c.CONSTRAINT_NAME
                            FROM ALL_CONSTRAINTS c
                            JOIN ALL_CONS_COLUMNS cc
                              ON cc.OWNER = c.OWNER AND cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME
                             AND cc.TABLE_NAME = c.TABLE_NAME
                            WHERE c.OWNER = 'FINANCE' AND c.TABLE_NAME = 'OUTBOX_MESSAGES'
                              AND c.CONSTRAINT_TYPE = 'P'
                            GROUP BY c.CONSTRAINT_NAME
                            HAVING COUNT(*) = 1 AND MIN(cc.COLUMN_NAME) = 'ID'
                        );
                        IF v_key_count <> 1 THEN
                            RAISE_APPLICATION_ERROR(-20002, 'Finance OUTBOX_MESSAGES must have a primary key on ID.');
                        END IF;
                    END IF;

                    SELECT COUNT(*) INTO v_index_count
                    FROM (
                        SELECT INDEX_NAME
                        FROM ALL_IND_COLUMNS
                        WHERE INDEX_OWNER = 'FINANCE' AND TABLE_OWNER = 'FINANCE'
                          AND TABLE_NAME = 'OUTBOX_MESSAGES'
                        GROUP BY INDEX_NAME
                        HAVING COUNT(*) = 1 AND MIN(COLUMN_NAME) = 'PROCESSED_ON'
                    );
                    IF v_index_count = 0 THEN
                        EXECUTE IMMEDIATE 'CREATE INDEX "FINANCE"."IX_FINANCE_OutboxMessages_ProcessedOn" ON "FINANCE"."OUTBOX_MESSAGES" ("PROCESSED_ON")';
                    END IF;
                END;
                """);

            migrationBuilder.Sql("""
                DECLARE
                    v_table_count PLS_INTEGER;
                    v_shape_count PLS_INTEGER;
                    v_key_count PLS_INTEGER;
                    v_index_count PLS_INTEGER;
                BEGIN
                    SELECT COUNT(*) INTO v_table_count
                    FROM ALL_TABLES
                    WHERE OWNER = 'FINANCE' AND TABLE_NAME = 'INBOX_MESSAGES';

                    IF v_table_count = 0 THEN
                        EXECUTE IMMEDIATE q'~CREATE TABLE "FINANCE"."INBOX_MESSAGES" (
                            "EVENT_ID" RAW(16) NOT NULL,
                            "HANDLER_NAME" VARCHAR2(500) NOT NULL,
                            "PROCESSED_ON" TIMESTAMP NOT NULL,
                            CONSTRAINT "PK_FINANCE_INBOX_MESSAGES" PRIMARY KEY ("EVENT_ID", "HANDLER_NAME")
                        )~';
                    ELSE
                        SELECT COUNT(*) INTO v_shape_count
                        FROM ALL_TAB_COLUMNS
                        WHERE OWNER = 'FINANCE' AND TABLE_NAME = 'INBOX_MESSAGES'
                          AND (
                            (COLUMN_NAME = 'EVENT_ID' AND DATA_TYPE = 'RAW' AND DATA_LENGTH = 16 AND NULLABLE = 'N') OR
                            (COLUMN_NAME = 'HANDLER_NAME' AND DATA_TYPE = 'VARCHAR2' AND CHAR_LENGTH = 500 AND NULLABLE = 'N') OR
                            (COLUMN_NAME = 'PROCESSED_ON' AND DATA_TYPE LIKE 'TIMESTAMP%' AND NULLABLE = 'N')
                          );
                        IF v_shape_count <> 3 THEN
                            RAISE_APPLICATION_ERROR(-20003, 'Finance INBOX_MESSAGES has an incompatible schema; deduplication rows were not changed.');
                        END IF;

                        SELECT COUNT(*) INTO v_key_count
                        FROM (
                            SELECT c.CONSTRAINT_NAME
                            FROM ALL_CONSTRAINTS c
                            JOIN ALL_CONS_COLUMNS cc
                              ON cc.OWNER = c.OWNER AND cc.CONSTRAINT_NAME = c.CONSTRAINT_NAME
                             AND cc.TABLE_NAME = c.TABLE_NAME
                            WHERE c.OWNER = 'FINANCE' AND c.TABLE_NAME = 'INBOX_MESSAGES'
                              AND c.CONSTRAINT_TYPE = 'P'
                            GROUP BY c.CONSTRAINT_NAME
                            HAVING COUNT(*) = 2
                               AND SUM(CASE WHEN cc.COLUMN_NAME = 'EVENT_ID' THEN 1 ELSE 0 END) = 1
                               AND SUM(CASE WHEN cc.COLUMN_NAME = 'HANDLER_NAME' THEN 1 ELSE 0 END) = 1
                        );
                        IF v_key_count <> 1 THEN
                            RAISE_APPLICATION_ERROR(-20004, 'Finance INBOX_MESSAGES must have a composite primary key on EVENT_ID and HANDLER_NAME.');
                        END IF;
                    END IF;

                    SELECT COUNT(*) INTO v_index_count
                    FROM (
                        SELECT INDEX_NAME
                        FROM ALL_IND_COLUMNS
                        WHERE INDEX_OWNER = 'FINANCE' AND TABLE_OWNER = 'FINANCE'
                          AND TABLE_NAME = 'INBOX_MESSAGES'
                        GROUP BY INDEX_NAME
                        HAVING COUNT(*) = 1 AND MIN(COLUMN_NAME) = 'PROCESSED_ON'
                    );
                    IF v_index_count = 0 THEN
                        EXECUTE IMMEDIATE 'CREATE INDEX "FINANCE"."IX_FINANCE_InboxMessages_ProcessedOn" ON "FINANCE"."INBOX_MESSAGES" ("PROCESSED_ON")';
                    END IF;
                END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Keep module-owned Outbox/Inbox tables and their rows on rollback. They may
            // predate this migration because Core's initializer previously provisioned them.
            migrationBuilder.RenameTable(
                name: "RECORDED_PAYMENTS",
                schema: "FINANCE",
                newName: "RECORDED_PAYMENTS");

            migrationBuilder.RenameTable(
                name: "PAYMENT_REFUNDS",
                schema: "FINANCE",
                newName: "PAYMENT_REFUNDS");

            migrationBuilder.RenameTable(
                name: "PAYMENT_RECEIPTS",
                schema: "FINANCE",
                newName: "PAYMENT_RECEIPTS");

            migrationBuilder.RenameTable(
                name: "PAYMENT_ALLOCATIONS",
                schema: "FINANCE",
                newName: "PAYMENT_ALLOCATIONS");

            migrationBuilder.RenameTable(
                name: "CUSTOMER_INVOICES",
                schema: "FINANCE",
                newName: "CUSTOMER_INVOICES");

            migrationBuilder.RenameTable(
                name: "CUSTOMER_INVOICE_LINES",
                schema: "FINANCE",
                newName: "CUSTOMER_INVOICE_LINES");

            migrationBuilder.RenameTable(
                name: "CUSTOMER_INVOICE_ADJUSTMENTS",
                schema: "FINANCE",
                newName: "CUSTOMER_INVOICE_ADJUSTMENTS");
        }
    }
}
