using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "CATALOGPRICING");

            migrationBuilder.CreateTable(
                name: "CATALOG_ITEMS",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    CATEGORY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CATALOG_ITEMS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    EVENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    HANDLER_NAME = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_INBOX_MESSAGES", x => new { x.EVENT_ID, x.HANDLER_NAME });
                }
            );

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    CONTENT = table.Column<string>(type: "CLOB", nullable: false),
                    OCCURRED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PROCESSED_ON = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RETRY_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ERROR = table.Column<string>(type: "CLOB", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OUTBOX_MESSAGES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "PRICE_BOOKS",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    DEFAULT_CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PRICE_BOOKS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "TAX_CATEGORIES",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    CODE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    RATE_PERCENTAGE = table.Column<decimal>(
                        type: "DECIMAL(9,6)",
                        precision: 9,
                        scale: 6,
                        nullable: false
                    ),
                    IS_INCLUSIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TAX_CATEGORIES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "PRICE_BOOK_VERSIONS",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_BOOK_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    VERSION_NUMBER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EFFECTIVE_FROM_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EFFECTIVE_TO_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    PUBLISHED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CONFIGURATION_IDEMPOTENCY_KEY = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PRICE_BOOK_VERSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_BOOK_VERSIONS_PRICE_BOOKS_PRICE_BOOK_ID",
                        column: x => x.PRICE_BOOK_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "PRICE_BOOKS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "OFFERINGS",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CATALOG_ITEM_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PUBLISHED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RETIRED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DEFAULT_CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    TAX_CATEGORY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICING_UNIT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OFFERINGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OFFERINGS_CATALOG_ITEMS_CATALOG_ITEM_ID",
                        column: x => x.CATALOG_ITEM_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "CATALOG_ITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_OFFERINGS_TAX_CATEGORIES_TAX_CATEGORY_ID",
                        column: x => x.TAX_CATEGORY_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "TAX_CATEGORIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CUSTOMER_AGREEMENT_RATES",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AGREEMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    UNIT_PRICE = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    EFFECTIVE_FROM_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EFFECTIVE_TO_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CUSTOMER_AGREEMENT_RATES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CUSTOMER_AGREEMENT_RATES_OFFERINGS_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "OFFERINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "DISCOUNT_RULES",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STACKING_POLICY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CALCULATION_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VALUE = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: true
                    ),
                    CONDITION_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    EFFECTIVE_FROM_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EFFECTIVE_TO_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DISCOUNT_RULES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DISCOUNT_RULES_OFFERINGS_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "OFFERINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PRICE_ENTRIES",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_BOOK_VERSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    UNIT_PRICE = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PRICE_ENTRIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_ENTRIES_OFFERINGS_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "OFFERINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_PRICE_ENTRIES_PRICE_BOOK_VERSIONS_PRICE_BOOK_VERSION_ID",
                        column: x => x.PRICE_BOOK_VERSION_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "PRICE_BOOK_VERSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PRICE_QUOTES",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    QUOTE_NUMBER = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    CALCULATION_IDEMPOTENCY_KEY = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SCHEDULABLE_RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    QUANTITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REQUESTED_START_UTC = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    REQUESTED_END_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    SUBTOTAL_AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    DISCOUNT_AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    TAX_AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    ROUNDING_ADJUSTMENT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    GRAND_TOTAL = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PRICE_QUOTES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_QUOTES_OFFERINGS_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "OFFERINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PRICING_RULES",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONDITION_JSON = table.Column<string>(type: "CLOB", nullable: false),
                    CALCULATION_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STACKING_POLICY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    UNIT_PRICE = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    EFFECTIVE_FROM_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EFFECTIVE_TO_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PRICING_RULES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICING_RULES_OFFERINGS_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "OFFERINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "RESOURCE_RENTAL_OFFERINGS",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRICE_BOOK_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    VERSION = table.Column<long>(
                        type: "NUMBER(19)",
                        nullable: false,
                        defaultValue: 1L
                    ),
                    RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MIN_DURATION_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    MAX_DURATION_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    INCREMENT_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RESOURCE_RENTAL_OFFERINGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_RESOURCE_RENTAL_OFFERINGS_OFFERINGS_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "OFFERINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_RESOURCE_RENTAL_OFFERINGS_PRICE_BOOKS_PRICE_BOOK_ID",
                        column: x => x.PRICE_BOOK_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "PRICE_BOOKS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PRICE_QUOTE_LINES",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_QUOTE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    LINE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PRICE_QUOTE_LINES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_QUOTE_LINES_PRICE_QUOTES_PRICE_QUOTE_ID",
                        column: x => x.PRICE_QUOTE_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "PRICE_QUOTES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PRICE_QUOTE_OVERRIDES",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_QUOTE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ORIGINAL_GRAND_TOTAL = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    ADJUSTMENT_AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    OVERRIDDEN_GRAND_TOTAL = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APPLIED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IDEMPOTENCY_KEY = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PRICE_QUOTE_OVERRIDES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_QUOTE_OVERRIDES_PRICE_QUOTES_PRICE_QUOTE_ID",
                        column: x => x.PRICE_QUOTE_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "PRICE_QUOTES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PRICE_SNAPSHOTS",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_QUOTE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESERVATION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PAYER_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    QUANTITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REQUESTED_START_UTC = table.Column<DateTime>(
                        type: "TIMESTAMP",
                        nullable: false
                    ),
                    REQUESTED_END_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    SUBTOTAL_AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    DISCOUNT_AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    TAX_AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    ROUNDING_ADJUSTMENT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    GRAND_TOTAL = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CAPTURE_IDEMPOTENCY_KEY = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CAPTURED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    BOUND_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    BOUND_BY_ACTOR_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PRICE_SNAPSHOTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_SNAPSHOTS_PRICE_QUOTES_PRICE_QUOTE_ID",
                        column: x => x.PRICE_QUOTE_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "PRICE_QUOTES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PRICE_SNAPSHOT_LINES",
                schema: "CATALOGPRICING",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_SNAPSHOT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    LINE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PRICE_SNAPSHOT_LINES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_SNAPSHOT_LINES_PRICE_SNAPSHOTS_PRICE_SNAPSHOT_ID",
                        column: x => x.PRICE_SNAPSHOT_ID,
                        principalSchema: "CATALOGPRICING",
                        principalTable: "PRICE_SNAPSHOTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CATALOG_ITEMS_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "CATALOG_ITEMS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CATALOG_ITEMS_TENANT_ID_CODE",
                schema: "CATALOGPRICING",
                table: "CATALOG_ITEMS",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CATALOG_ITEMS_TENANT_ID_STATUS",
                schema: "CATALOGPRICING",
                table: "CATALOG_ITEMS",
                columns: new[] { "TENANT_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_AGREEMENT_RATES_AGREEMENT_ID",
                schema: "CATALOGPRICING",
                table: "CUSTOMER_AGREEMENT_RATES",
                column: "AGREEMENT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_AGREEMENT_RATES_EFFECTIVE_FROM_UTC_EFFECTIVE_TO_UTC",
                schema: "CATALOGPRICING",
                table: "CUSTOMER_AGREEMENT_RATES",
                columns: new[] { "EFFECTIVE_FROM_UTC", "EFFECTIVE_TO_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_AGREEMENT_RATES_OFFERING_ID",
                schema: "CATALOGPRICING",
                table: "CUSTOMER_AGREEMENT_RATES",
                column: "OFFERING_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_AGREEMENT_RATES_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "CUSTOMER_AGREEMENT_RATES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_AGREEMENT_RATES_TENANT_ID_PARTY_ID_OFFERING_ID",
                schema: "CATALOGPRICING",
                table: "CUSTOMER_AGREEMENT_RATES",
                columns: new[] { "TENANT_ID", "PARTY_ID", "OFFERING_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_DISCOUNT_RULES_EFFECTIVE_FROM_UTC_EFFECTIVE_TO_UTC",
                schema: "CATALOGPRICING",
                table: "DISCOUNT_RULES",
                columns: new[] { "EFFECTIVE_FROM_UTC", "EFFECTIVE_TO_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_DISCOUNT_RULES_OFFERING_ID",
                schema: "CATALOGPRICING",
                table: "DISCOUNT_RULES",
                column: "OFFERING_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DISCOUNT_RULES_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "DISCOUNT_RULES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DISCOUNT_RULES_TENANT_ID_OFFERING_ID_PRIORITY",
                schema: "CATALOGPRICING",
                table: "DISCOUNT_RULES",
                columns: new[] { "TENANT_ID", "OFFERING_ID", "PRIORITY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CATALOGPRICING_InboxMessages_ProcessedOn",
                schema: "CATALOGPRICING",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OFFERINGS_CATALOG_ITEM_ID",
                schema: "CATALOGPRICING",
                table: "OFFERINGS",
                column: "CATALOG_ITEM_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OFFERINGS_TAX_CATEGORY_ID",
                schema: "CATALOGPRICING",
                table: "OFFERINGS",
                column: "TAX_CATEGORY_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OFFERINGS_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "OFFERINGS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_OFFERINGS_TENANT_ID_CATALOG_ITEM_ID",
                schema: "CATALOGPRICING",
                table: "OFFERINGS",
                columns: new[] { "TENANT_ID", "CATALOG_ITEM_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OFFERINGS_TENANT_ID_STATUS",
                schema: "CATALOGPRICING",
                table: "OFFERINGS",
                columns: new[] { "TENANT_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_OFFERINGS_TENANT_ID_TAX_CATEGORY_ID",
                schema: "CATALOGPRICING",
                table: "OFFERINGS",
                columns: new[] { "TENANT_ID", "TAX_CATEGORY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CATALOGPRICING_OutboxMessages_ProcessedOn",
                schema: "CATALOGPRICING",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOK_VERSIONS_PRICE_BOOK_ID_STATUS_EFFECTIVE_FROM_UTC_EFFECTIVE_TO_UTC",
                schema: "CATALOGPRICING",
                table: "PRICE_BOOK_VERSIONS",
                columns: new[]
                {
                    "PRICE_BOOK_ID",
                    "STATUS",
                    "EFFECTIVE_FROM_UTC",
                    "EFFECTIVE_TO_UTC",
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOK_VERSIONS_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_BOOK_VERSIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOK_VERSIONS_TENANT_ID_CONFIGURATION_IDEMPOTENCY_KEY",
                schema: "CATALOGPRICING",
                table: "PRICE_BOOK_VERSIONS",
                columns: new[] { "TENANT_ID", "CONFIGURATION_IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"CONFIGURATION_IDEMPOTENCY_KEY\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOK_VERSIONS_TENANT_ID_PRICE_BOOK_ID_VERSION_NUMBER",
                schema: "CATALOGPRICING",
                table: "PRICE_BOOK_VERSIONS",
                columns: new[] { "TENANT_ID", "PRICE_BOOK_ID", "VERSION_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOKS_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_BOOKS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOKS_TENANT_ID_CODE",
                schema: "CATALOGPRICING",
                table: "PRICE_BOOKS",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOKS_TENANT_ID_STATUS",
                schema: "CATALOGPRICING",
                table: "PRICE_BOOKS",
                columns: new[] { "TENANT_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_ENTRIES_OFFERING_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_ENTRIES",
                column: "OFFERING_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_ENTRIES_PRICE_BOOK_VERSION_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_ENTRIES",
                column: "PRICE_BOOK_VERSION_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_ENTRIES_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_ENTRIES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_ENTRIES_TENANT_ID_PRICE_BOOK_VERSION_ID_OFFERING_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_ENTRIES",
                columns: new[] { "TENANT_ID", "PRICE_BOOK_VERSION_ID", "OFFERING_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTE_LINES_PRICE_QUOTE_ID_SORT_ORDER",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTE_LINES",
                columns: new[] { "PRICE_QUOTE_ID", "SORT_ORDER" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTE_LINES_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTE_LINES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTE_OVERRIDES_PRICE_QUOTE_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTE_OVERRIDES",
                column: "PRICE_QUOTE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTE_OVERRIDES_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTE_OVERRIDES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTE_OVERRIDES_TENANT_ID_IDEMPOTENCY_KEY",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTE_OVERRIDES",
                columns: new[] { "TENANT_ID", "IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTE_OVERRIDES_TENANT_ID_PRICE_QUOTE_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTE_OVERRIDES",
                columns: new[] { "TENANT_ID", "PRICE_QUOTE_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_EXPIRES_AT_UTC_STATUS",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                columns: new[] { "EXPIRES_AT_UTC", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_OFFERING_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                column: "OFFERING_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_CALCULATION_IDEMPOTENCY_KEY",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                columns: new[] { "TENANT_ID", "CALCULATION_IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL AND \"CALCULATION_IDEMPOTENCY_KEY\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_PARTY_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                columns: new[] { "TENANT_ID", "PARTY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_QUOTE_NUMBER",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                columns: new[] { "TENANT_ID", "QUOTE_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_SCHEDULABLE_RESOURCE_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_QUOTES",
                columns: new[] { "TENANT_ID", "SCHEDULABLE_RESOURCE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOT_LINES_PRICE_SNAPSHOT_ID_SORT_ORDER",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOT_LINES",
                columns: new[] { "PRICE_SNAPSHOT_ID", "SORT_ORDER" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOT_LINES_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOT_LINES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOTS_PRICE_QUOTE_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS",
                column: "PRICE_QUOTE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOTS_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOTS_TENANT_ID_CAPTURE_IDEMPOTENCY_KEY",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS",
                columns: new[] { "TENANT_ID", "CAPTURE_IDEMPOTENCY_KEY" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOTS_TENANT_ID_RESERVATION_ID_STATUS",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS",
                columns: new[] { "TENANT_ID", "RESERVATION_ID", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_SNAPSHOTS_TENANT_ID_RESOURCE_ID",
                schema: "CATALOGPRICING",
                table: "PRICE_SNAPSHOTS",
                columns: new[] { "TENANT_ID", "RESOURCE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICING_RULES_EFFECTIVE_FROM_UTC_EFFECTIVE_TO_UTC",
                schema: "CATALOGPRICING",
                table: "PRICING_RULES",
                columns: new[] { "EFFECTIVE_FROM_UTC", "EFFECTIVE_TO_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICING_RULES_OFFERING_ID",
                schema: "CATALOGPRICING",
                table: "PRICING_RULES",
                column: "OFFERING_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICING_RULES_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "PRICING_RULES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PRICING_RULES_TENANT_ID_OFFERING_ID_PRIORITY",
                schema: "CATALOGPRICING",
                table: "PRICING_RULES",
                columns: new[] { "TENANT_ID", "OFFERING_ID", "PRIORITY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_OFFERING_ID",
                schema: "CATALOGPRICING",
                table: "RESOURCE_RENTAL_OFFERINGS",
                column: "OFFERING_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_PRICE_BOOK_ID",
                schema: "CATALOGPRICING",
                table: "RESOURCE_RENTAL_OFFERINGS",
                column: "PRICE_BOOK_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_RESOURCE_ID",
                schema: "CATALOGPRICING",
                table: "RESOURCE_RENTAL_OFFERINGS",
                column: "RESOURCE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "RESOURCE_RENTAL_OFFERINGS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_TENANT_ID_OFFERING_ID",
                schema: "CATALOGPRICING",
                table: "RESOURCE_RENTAL_OFFERINGS",
                columns: new[] { "TENANT_ID", "OFFERING_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_TENANT_ID_PRICE_BOOK_ID",
                schema: "CATALOGPRICING",
                table: "RESOURCE_RENTAL_OFFERINGS",
                columns: new[] { "TENANT_ID", "PRICE_BOOK_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_TAX_CATEGORIES_TENANT_ID",
                schema: "CATALOGPRICING",
                table: "TAX_CATEGORIES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_TAX_CATEGORIES_TENANT_ID_CODE",
                schema: "CATALOGPRICING",
                table: "TAX_CATEGORIES",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "CUSTOMER_AGREEMENT_RATES", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "DISCOUNT_RULES", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "INBOX_MESSAGES", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "OUTBOX_MESSAGES", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "PRICE_ENTRIES", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "PRICE_QUOTE_LINES", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "PRICE_QUOTE_OVERRIDES", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "PRICE_SNAPSHOT_LINES", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "PRICING_RULES", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "RESOURCE_RENTAL_OFFERINGS", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "PRICE_BOOK_VERSIONS", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "PRICE_SNAPSHOTS", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "PRICE_BOOKS", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "PRICE_QUOTES", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "OFFERINGS", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "CATALOG_ITEMS", schema: "CATALOGPRICING");

            migrationBuilder.DropTable(name: "TAX_CATEGORIES", schema: "CATALOGPRICING");
        }
    }
}
