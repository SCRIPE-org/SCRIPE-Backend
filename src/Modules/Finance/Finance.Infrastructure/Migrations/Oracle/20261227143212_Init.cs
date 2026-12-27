using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Finance.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "FINANCE");

            migrationBuilder.CreateTable(
                name: "CUSTOMER_INVOICES",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INVOICE_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CUSTOMER_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYER_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESERVATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_SNAPSHOT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCHEDULABLE_RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FACILITY_RESOURCE_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCOPE_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SITE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SOURCE_ENTITY_TYPE_KEY = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: true),
                    SOURCE_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    SUBTOTAL_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    DISCOUNT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TAX_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TOTAL_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    ADJUSTMENT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false, defaultValue: 0m),
                    PAID_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
                    ISSUED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    DUE_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    SOURCE = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    SOURCE_REFERENCE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CUSTOMER_INVOICES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTOR_KEY = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    OPERATION = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: false),
                    KEY_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    PAYLOAD_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    STATUS = table.Column<short>(type: "NUMBER(5)", nullable: false),
                    SNAPSHOT_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    IS_ENCRYPTED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    CREATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    COMPLETED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    LEASE_EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IDEMPOTENCY_RECEIPTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "FINANCE",
                columns: table => new
                {
                    EVENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    HANDLER_NAME = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOX_MESSAGES", x => new { x.EVENT_ID, x.HANDLER_NAME });
                });

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    CONTENT = table.Column<string>(type: "CLOB", nullable: false),
                    OCCURRED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RETRY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERROR = table.Column<string>(type: "CLOB", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX_MESSAGES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "RECORDED_PAYMENTS",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYMENT_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    METHOD = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    ALLOCATED_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    VERSION = table.Column<long>(type: "NUMBER(19)", nullable: false, defaultValue: 1L),
                    PAYER_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESERVATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCHEDULABLE_RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FACILITY_RESOURCE_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCOPE_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SITE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SOURCE_ENTITY_TYPE_KEY = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: true),
                    SOURCE_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RECORDED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    RECORDED_BY_ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    EXTERNAL_REFERENCE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RECORDED_PAYMENTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "CUSTOMER_INVOICE_ADJUSTMENTS",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CUSTOMER_INVOICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PREVIOUS_PRICE_SNAPSHOT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    REPLACEMENT_PRICE_SNAPSHOT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TRANSITION_CODE = table.Column<string>(type: "VARCHAR2(16)", maxLength: 16, nullable: false),
                    ADJUSTED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ADJUSTED_BY_ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CUSTOMER_INVOICE_ADJUSTMENTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CUSTOMER_INVOICE_ADJUSTMENTS_CUSTOMER_INVOICES_CUSTOMER_INVOICE_ID",
                        column: x => x.CUSTOMER_INVOICE_ID,
                        principalSchema: "FINANCE",
                        principalTable: "CUSTOMER_INVOICES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CUSTOMER_INVOICE_LINES",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    INVOICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    LINE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    QUANTITY = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    UNIT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    DISCOUNT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TAX_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TOTAL_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PRICE_SNAPSHOT_LINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SCOPE_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SITE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FACILITY_RESOURCE_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SOURCE_ENTITY_TYPE_KEY = table.Column<string>(type: "VARCHAR2(128)", maxLength: 128, nullable: true),
                    SOURCE_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ALLOCATED_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false, defaultValue: 0m),
                    REFUNDED_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false, defaultValue: 0m),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CUSTOMER_INVOICE_LINES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CUSTOMER_INVOICE_LINES_CUSTOMER_INVOICES_INVOICE_ID",
                        column: x => x.INVOICE_ID,
                        principalSchema: "FINANCE",
                        principalTable: "CUSTOMER_INVOICES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PAYMENT_ALLOCATIONS",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    INVOICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    ALLOCATED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYMENT_ALLOCATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYMENT_ALLOCATIONS_CUSTOMER_INVOICES_INVOICE_ID",
                        column: x => x.INVOICE_ID,
                        principalSchema: "FINANCE",
                        principalTable: "CUSTOMER_INVOICES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PAYMENT_ALLOCATIONS_RECORDED_PAYMENTS_PAYMENT_ID",
                        column: x => x.PAYMENT_ID,
                        principalSchema: "FINANCE",
                        principalTable: "RECORDED_PAYMENTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PAYMENT_RECEIPTS",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RECORDED_PAYMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RECEIPT_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    ISSUED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    ISSUED_BY_ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACKNOWLEDGEMENT_NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYMENT_RECEIPTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYMENT_RECEIPTS_RECORDED_PAYMENTS_RECORDED_PAYMENT_ID",
                        column: x => x.RECORDED_PAYMENT_ID,
                        principalSchema: "FINANCE",
                        principalTable: "RECORDED_PAYMENTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PAYMENT_REFUNDS",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    RECORDED_PAYMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CUSTOMER_INVOICE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    IDEMPOTENCY_KEY = table.Column<string>(type: "VARCHAR2(120)", maxLength: 120, nullable: false),
                    REASON = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    REFUNDED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REFUNDED_BY_ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EXTERNAL_REFERENCE = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYMENT_REFUNDS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYMENT_REFUNDS_CUSTOMER_INVOICES_CUSTOMER_INVOICE_ID",
                        column: x => x.CUSTOMER_INVOICE_ID,
                        principalSchema: "FINANCE",
                        principalTable: "CUSTOMER_INVOICES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PAYMENT_REFUNDS_RECORDED_PAYMENTS_RECORDED_PAYMENT_ID",
                        column: x => x.RECORDED_PAYMENT_ID,
                        principalSchema: "FINANCE",
                        principalTable: "RECORDED_PAYMENTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PAYMENT_ALLOCATION_LINES",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYMENT_ALLOCATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CUSTOMER_INVOICE_LINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    SCOPE_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SITE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FACILITY_RESOURCE_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYMENT_ALLOCATION_LINES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYMENT_ALLOCATION_LINES_CUSTOMER_INVOICE_LINES_CUSTOMER_INVOICE_LINE_ID",
                        column: x => x.CUSTOMER_INVOICE_LINE_ID,
                        principalSchema: "FINANCE",
                        principalTable: "CUSTOMER_INVOICE_LINES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PAYMENT_ALLOCATION_LINES_PAYMENT_ALLOCATIONS_PAYMENT_ALLOCATION_ID",
                        column: x => x.PAYMENT_ALLOCATION_ID,
                        principalSchema: "FINANCE",
                        principalTable: "PAYMENT_ALLOCATIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PAYMENT_REFUND_LINES",
                schema: "FINANCE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PAYMENT_REFUND_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CUSTOMER_INVOICE_LINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    SCOPE_LEVEL = table.Column<int>(type: "NUMBER(10)", nullable: false, defaultValue: 0),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SITE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FACILITY_RESOURCE_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PAYMENT_REFUND_LINES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PAYMENT_REFUND_LINES_CUSTOMER_INVOICE_LINES_CUSTOMER_INVOICE_LINE_ID",
                        column: x => x.CUSTOMER_INVOICE_LINE_ID,
                        principalSchema: "FINANCE",
                        principalTable: "CUSTOMER_INVOICE_LINES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PAYMENT_REFUND_LINES_PAYMENT_REFUNDS_PAYMENT_REFUND_ID",
                        column: x => x.PAYMENT_REFUND_ID,
                        principalSchema: "FINANCE",
                        principalTable: "PAYMENT_REFUNDS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_ADJUSTMENTS_CUSTOMER_INVOICE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_ADJUSTMENTS",
                column: "CUSTOMER_INVOICE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_ADJUSTMENTS_TENANT_ID_CUSTOMER_INVOICE_ID_ADJUSTED_AT_UTC",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_ADJUSTMENTS",
                columns: new[] { "TENANT_ID", "CUSTOMER_INVOICE_ID", "ADJUSTED_AT_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_ADJUSTMENTS_TENANT_ID_REPLACEMENT_PRICE_SNAPSHOT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_ADJUSTMENTS",
                columns: new[] { "TENANT_ID", "REPLACEMENT_PRICE_SNAPSHOT_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_INVOICE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                column: "INVOICE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "BRANCH_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_DEPARTMENT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "DEPARTMENT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_FACILITY_RESOURCE_PROFILE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "FACILITY_RESOURCE_PROFILE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_INVOICE_ID_SORT_ORDER",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "INVOICE_ID", "SORT_ORDER" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_PRICE_SNAPSHOT_LINE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "PRICE_SNAPSHOT_LINE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_SITE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "SITE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICE_LINES_TENANT_ID_SOURCE_ENTITY_TYPE_KEY_SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICE_LINES",
                columns: new[] { "TENANT_ID", "SOURCE_ENTITY_TYPE_KEY", "SOURCE_ENTITY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "BRANCH_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_CUSTOMER_CONTACT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "CUSTOMER_CONTACT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_DEPARTMENT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "DEPARTMENT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_INVOICE_NUMBER",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "INVOICE_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_PAYER_CONTACT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "PAYER_CONTACT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_PRICE_SNAPSHOT_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "PRICE_SNAPSHOT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_RESERVATION_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "RESERVATION_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"RESERVATION_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_SCHEDULABLE_RESOURCE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "SCHEDULABLE_RESOURCE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_SITE_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "SITE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_SOURCE_ENTITY_TYPE_KEY_SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "SOURCE_ENTITY_TYPE_KEY", "SOURCE_ENTITY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_INVOICES_TENANT_ID_SOURCE_REFERENCE",
                schema: "FINANCE",
                table: "CUSTOMER_INVOICES",
                columns: new[] { "TENANT_ID", "SOURCE_REFERENCE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"SOURCE_REFERENCE\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "FINANCE",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "FINANCE",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_FINANCE_InboxMessages_ProcessedOn",
                schema: "FINANCE",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_FINANCE_OutboxMessages_ProcessedOn",
                schema: "FINANCE",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_CUSTOMER_INVOICE_LINE_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                column: "CUSTOMER_INVOICE_LINE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_PAYMENT_ALLOCATION_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                column: "PAYMENT_ALLOCATION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_TENANT_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                columns: new[] { "TENANT_ID", "BRANCH_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_TENANT_ID_CUSTOMER_INVOICE_LINE_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                columns: new[] { "TENANT_ID", "CUSTOMER_INVOICE_LINE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_TENANT_ID_FACILITY_RESOURCE_PROFILE_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                columns: new[] { "TENANT_ID", "FACILITY_RESOURCE_PROFILE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATION_LINES_TENANT_ID_PAYMENT_ALLOCATION_ID_CUSTOMER_INVOICE_LINE_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATION_LINES",
                columns: new[] { "TENANT_ID", "PAYMENT_ALLOCATION_ID", "CUSTOMER_INVOICE_LINE_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATIONS_INVOICE_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATIONS",
                column: "INVOICE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATIONS_PAYMENT_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATIONS",
                column: "PAYMENT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATIONS_TENANT_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATIONS_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATIONS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATIONS_TENANT_ID_INVOICE_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATIONS",
                columns: new[] { "TENANT_ID", "INVOICE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_ALLOCATIONS_TENANT_ID_PAYMENT_ID",
                schema: "FINANCE",
                table: "PAYMENT_ALLOCATIONS",
                columns: new[] { "TENANT_ID", "PAYMENT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_RECEIPTS_RECORDED_PAYMENT_ID",
                schema: "FINANCE",
                table: "PAYMENT_RECEIPTS",
                column: "RECORDED_PAYMENT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_RECEIPTS_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "FINANCE",
                table: "PAYMENT_RECEIPTS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_RECEIPTS_TENANT_ID_RECEIPT_NUMBER",
                schema: "FINANCE",
                table: "PAYMENT_RECEIPTS",
                columns: new[] { "TENANT_ID", "RECEIPT_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_RECEIPTS_TENANT_ID_RECORDED_PAYMENT_ID",
                schema: "FINANCE",
                table: "PAYMENT_RECEIPTS",
                columns: new[] { "TENANT_ID", "RECORDED_PAYMENT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_CUSTOMER_INVOICE_LINE_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                column: "CUSTOMER_INVOICE_LINE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_PAYMENT_REFUND_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                column: "PAYMENT_REFUND_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_TENANT_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                columns: new[] { "TENANT_ID", "BRANCH_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_TENANT_ID_CUSTOMER_INVOICE_LINE_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                columns: new[] { "TENANT_ID", "CUSTOMER_INVOICE_LINE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_TENANT_ID_FACILITY_RESOURCE_PROFILE_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                columns: new[] { "TENANT_ID", "FACILITY_RESOURCE_PROFILE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUND_LINES_TENANT_ID_PAYMENT_REFUND_ID_CUSTOMER_INVOICE_LINE_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUND_LINES",
                columns: new[] { "TENANT_ID", "PAYMENT_REFUND_ID", "CUSTOMER_INVOICE_LINE_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUNDS_CUSTOMER_INVOICE_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUNDS",
                column: "CUSTOMER_INVOICE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUNDS_RECORDED_PAYMENT_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUNDS",
                column: "RECORDED_PAYMENT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUNDS_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "FINANCE",
                table: "PAYMENT_REFUNDS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PAYMENT_REFUNDS_TENANT_ID_RECORDED_PAYMENT_ID_CUSTOMER_INVOICE_ID",
                schema: "FINANCE",
                table: "PAYMENT_REFUNDS",
                columns: new[] { "TENANT_ID", "RECORDED_PAYMENT_ID", "CUSTOMER_INVOICE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_BRANCH_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "BRANCH_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_DEPARTMENT_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "DEPARTMENT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_PAYER_CONTACT_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "PAYER_CONTACT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_PAYMENT_NUMBER",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "PAYMENT_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_RESERVATION_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "RESERVATION_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_SCHEDULABLE_RESOURCE_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "SCHEDULABLE_RESOURCE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_SITE_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "SITE_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_RECORDED_PAYMENTS_TENANT_ID_SOURCE_ENTITY_TYPE_KEY_SOURCE_ENTITY_ID",
                schema: "FINANCE",
                table: "RECORDED_PAYMENTS",
                columns: new[] { "TENANT_ID", "SOURCE_ENTITY_TYPE_KEY", "SOURCE_ENTITY_ID" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CUSTOMER_INVOICE_ADJUSTMENTS",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "OUTBOX_MESSAGES",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "PAYMENT_ALLOCATION_LINES",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "PAYMENT_RECEIPTS",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "PAYMENT_REFUND_LINES",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "PAYMENT_ALLOCATIONS",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "CUSTOMER_INVOICE_LINES",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "PAYMENT_REFUNDS",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "CUSTOMER_INVOICES",
                schema: "FINANCE");

            migrationBuilder.DropTable(
                name: "RECORDED_PAYMENTS",
                schema: "FINANCE");
        }
    }
}
