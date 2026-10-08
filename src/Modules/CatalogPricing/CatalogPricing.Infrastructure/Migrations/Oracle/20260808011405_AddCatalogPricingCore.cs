using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    /// <summary>
    /// Represents the AddCatalogPricingCore type.
    /// </summary>
    public partial class AddCatalogPricingCore : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CATALOG_ITEMS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    CATEGORY = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_CATALOG_ITEMS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "PRICE_BOOKS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    DEFAULT_CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_PRICE_BOOKS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "TAX_CATEGORIES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    RATE_PERCENTAGE = table.Column<decimal>(type: "DECIMAL(9,6)", precision: 9, scale: 6, nullable: false),
                    IS_INCLUSIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_TAX_CATEGORIES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "OFFERINGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CATALOG_ITEM_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(2000)", maxLength: 2000, nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    PUBLISHED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    RETIRED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DEFAULT_CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    PRICING_UNIT = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_OFFERINGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_OFFERINGS_CATALOG_ITEMS_CATALOG_ITEM_ID",
                        column: x => x.CATALOG_ITEM_ID,
                        principalTable: "CATALOG_ITEMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PRICE_BOOK_VERSIONS",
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
                    table.PrimaryKey("PK_PRICE_BOOK_VERSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_BOOK_VERSIONS_PRICE_BOOKS_PRICE_BOOK_ID",
                        column: x => x.PRICE_BOOK_ID,
                        principalTable: "PRICE_BOOKS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CUSTOMER_AGREEMENT_RATES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    AGREEMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    UNIT_PRICE = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    EFFECTIVE_FROM_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EFFECTIVE_TO_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_CUSTOMER_AGREEMENT_RATES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CUSTOMER_AGREEMENT_RATES_OFFERINGS_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalTable: "OFFERINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "DISCOUNT_RULES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STACKING_POLICY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CALCULATION_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VALUE = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: true),
                    CONDITION_JSON = table.Column<string>(type: "CLOB", nullable: true),
                    EFFECTIVE_FROM_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EFFECTIVE_TO_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_DISCOUNT_RULES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DISCOUNT_RULES_OFFERINGS_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalTable: "OFFERINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PRICE_QUOTES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    QUOTE_NUMBER = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    QUANTITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REQUESTED_START_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REQUESTED_END_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    SUBTOTAL_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    DISCOUNT_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    TAX_AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    ROUNDING_ADJUSTMENT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    GRAND_TOTAL = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_PRICE_QUOTES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_QUOTES_OFFERINGS_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalTable: "OFFERINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PRICING_RULES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    CONDITION_JSON = table.Column<string>(type: "CLOB", nullable: false),
                    CALCULATION_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    STACKING_POLICY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    UNIT_PRICE = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
                    EFFECTIVE_FROM_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EFFECTIVE_TO_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_PRICING_RULES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICING_RULES_OFFERINGS_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalTable: "OFFERINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "RESOURCE_RENTAL_OFFERINGS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RESOURCE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MIN_DURATION_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    MAX_DURATION_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    INCREMENT_MINUTES = table.Column<int>(type: "NUMBER(10)", nullable: true),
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
                    table.PrimaryKey("PK_RESOURCE_RENTAL_OFFERINGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_RESOURCE_RENTAL_OFFERINGS_OFFERINGS_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalTable: "OFFERINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PRICE_ENTRIES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_BOOK_VERSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OFFERING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRIORITY = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    UNIT_PRICE = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    CURRENCY_CODE = table.Column<string>(type: "VARCHAR2(3)", fixedLength: true, maxLength: 3, nullable: false),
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
                    table.PrimaryKey("PK_PRICE_ENTRIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_ENTRIES_OFFERINGS_OFFERING_ID",
                        column: x => x.OFFERING_ID,
                        principalTable: "OFFERINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_PRICE_ENTRIES_PRICE_BOOK_VERSIONS_PRICE_BOOK_VERSION_ID",
                        column: x => x.PRICE_BOOK_VERSION_ID,
                        principalTable: "PRICE_BOOK_VERSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PRICE_QUOTE_LINES",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRICE_QUOTE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: false),
                    LINE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    AMOUNT = table.Column<decimal>(type: "DECIMAL(18,4)", precision: 18, scale: 4, nullable: false),
                    SORT_ORDER = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_PRICE_QUOTE_LINES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PRICE_QUOTE_LINES_PRICE_QUOTES_PRICE_QUOTE_ID",
                        column: x => x.PRICE_QUOTE_ID,
                        principalTable: "PRICE_QUOTES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CATALOG_ITEMS_TENANT_ID",
                table: "CATALOG_ITEMS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CATALOG_ITEMS_TENANT_ID_CODE",
                table: "CATALOG_ITEMS",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_CATALOG_ITEMS_TENANT_ID_STATUS",
                table: "CATALOG_ITEMS",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_AGREEMENT_RATES_AGREEMENT_ID",
                table: "CUSTOMER_AGREEMENT_RATES",
                column: "AGREEMENT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_AGREEMENT_RATES_EFFECTIVE_FROM_UTC_EFFECTIVE_TO_UTC",
                table: "CUSTOMER_AGREEMENT_RATES",
                columns: new[] { "EFFECTIVE_FROM_UTC", "EFFECTIVE_TO_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_AGREEMENT_RATES_OFFERING_ID",
                table: "CUSTOMER_AGREEMENT_RATES",
                column: "OFFERING_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_AGREEMENT_RATES_TENANT_ID",
                table: "CUSTOMER_AGREEMENT_RATES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CUSTOMER_AGREEMENT_RATES_TENANT_ID_PARTY_ID_OFFERING_ID",
                table: "CUSTOMER_AGREEMENT_RATES",
                columns: new[] { "TENANT_ID", "PARTY_ID", "OFFERING_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_DISCOUNT_RULES_EFFECTIVE_FROM_UTC_EFFECTIVE_TO_UTC",
                table: "DISCOUNT_RULES",
                columns: new[] { "EFFECTIVE_FROM_UTC", "EFFECTIVE_TO_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_DISCOUNT_RULES_OFFERING_ID",
                table: "DISCOUNT_RULES",
                column: "OFFERING_ID");

            migrationBuilder.CreateIndex(
                name: "IX_DISCOUNT_RULES_TENANT_ID",
                table: "DISCOUNT_RULES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_DISCOUNT_RULES_TENANT_ID_OFFERING_ID_PRIORITY",
                table: "DISCOUNT_RULES",
                columns: new[] { "TENANT_ID", "OFFERING_ID", "PRIORITY" });

            migrationBuilder.CreateIndex(
                name: "IX_OFFERINGS_CATALOG_ITEM_ID",
                table: "OFFERINGS",
                column: "CATALOG_ITEM_ID");

            migrationBuilder.CreateIndex(
                name: "IX_OFFERINGS_TENANT_ID",
                table: "OFFERINGS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_OFFERINGS_TENANT_ID_CATALOG_ITEM_ID",
                table: "OFFERINGS",
                columns: new[] { "TENANT_ID", "CATALOG_ITEM_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_OFFERINGS_TENANT_ID_STATUS",
                table: "OFFERINGS",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOK_VERSIONS_PRICE_BOOK_ID_STATUS_EFFECTIVE_FROM_UTC_EFFECTIVE_TO_UTC",
                table: "PRICE_BOOK_VERSIONS",
                columns: new[] { "PRICE_BOOK_ID", "STATUS", "EFFECTIVE_FROM_UTC", "EFFECTIVE_TO_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOK_VERSIONS_TENANT_ID",
                table: "PRICE_BOOK_VERSIONS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOK_VERSIONS_TENANT_ID_PRICE_BOOK_ID_VERSION_NUMBER",
                table: "PRICE_BOOK_VERSIONS",
                columns: new[] { "TENANT_ID", "PRICE_BOOK_ID", "VERSION_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOKS_TENANT_ID",
                table: "PRICE_BOOKS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOKS_TENANT_ID_CODE",
                table: "PRICE_BOOKS",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_BOOKS_TENANT_ID_STATUS",
                table: "PRICE_BOOKS",
                columns: new[] { "TENANT_ID", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_ENTRIES_OFFERING_ID",
                table: "PRICE_ENTRIES",
                column: "OFFERING_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_ENTRIES_PRICE_BOOK_VERSION_ID",
                table: "PRICE_ENTRIES",
                column: "PRICE_BOOK_VERSION_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_ENTRIES_TENANT_ID",
                table: "PRICE_ENTRIES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_ENTRIES_TENANT_ID_PRICE_BOOK_VERSION_ID_OFFERING_ID",
                table: "PRICE_ENTRIES",
                columns: new[] { "TENANT_ID", "PRICE_BOOK_VERSION_ID", "OFFERING_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTE_LINES_PRICE_QUOTE_ID_SORT_ORDER",
                table: "PRICE_QUOTE_LINES",
                columns: new[] { "PRICE_QUOTE_ID", "SORT_ORDER" });

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTE_LINES_TENANT_ID",
                table: "PRICE_QUOTE_LINES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_EXPIRES_AT_UTC_STATUS",
                table: "PRICE_QUOTES",
                columns: new[] { "EXPIRES_AT_UTC", "STATUS" });

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_OFFERING_ID",
                table: "PRICE_QUOTES",
                column: "OFFERING_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID",
                table: "PRICE_QUOTES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_PARTY_ID",
                table: "PRICE_QUOTES",
                columns: new[] { "TENANT_ID", "PARTY_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_PRICE_QUOTES_TENANT_ID_QUOTE_NUMBER",
                table: "PRICE_QUOTES",
                columns: new[] { "TENANT_ID", "QUOTE_NUMBER" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_PRICING_RULES_EFFECTIVE_FROM_UTC_EFFECTIVE_TO_UTC",
                table: "PRICING_RULES",
                columns: new[] { "EFFECTIVE_FROM_UTC", "EFFECTIVE_TO_UTC" });

            migrationBuilder.CreateIndex(
                name: "IX_PRICING_RULES_OFFERING_ID",
                table: "PRICING_RULES",
                column: "OFFERING_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICING_RULES_TENANT_ID",
                table: "PRICING_RULES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_PRICING_RULES_TENANT_ID_OFFERING_ID_PRIORITY",
                table: "PRICING_RULES",
                columns: new[] { "TENANT_ID", "OFFERING_ID", "PRIORITY" });

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_OFFERING_ID",
                table: "RESOURCE_RENTAL_OFFERINGS",
                column: "OFFERING_ID");

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_RESOURCE_ID",
                table: "RESOURCE_RENTAL_OFFERINGS",
                column: "RESOURCE_ID");

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_TENANT_ID",
                table: "RESOURCE_RENTAL_OFFERINGS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_RESOURCE_RENTAL_OFFERINGS_TENANT_ID_OFFERING_ID",
                table: "RESOURCE_RENTAL_OFFERINGS",
                columns: new[] { "TENANT_ID", "OFFERING_ID" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_TAX_CATEGORIES_TENANT_ID",
                table: "TAX_CATEGORIES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TAX_CATEGORIES_TENANT_ID_CODE",
                table: "TAX_CATEGORIES",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CUSTOMER_AGREEMENT_RATES");

            migrationBuilder.DropTable(
                name: "DISCOUNT_RULES");

            migrationBuilder.DropTable(
                name: "PRICE_ENTRIES");

            migrationBuilder.DropTable(
                name: "PRICE_QUOTE_LINES");

            migrationBuilder.DropTable(
                name: "PRICING_RULES");

            migrationBuilder.DropTable(
                name: "RESOURCE_RENTAL_OFFERINGS");

            migrationBuilder.DropTable(
                name: "TAX_CATEGORIES");

            migrationBuilder.DropTable(
                name: "PRICE_BOOK_VERSIONS");

            migrationBuilder.DropTable(
                name: "PRICE_QUOTES");

            migrationBuilder.DropTable(
                name: "PRICE_BOOKS");

            migrationBuilder.DropTable(
                name: "OFFERINGS");

            migrationBuilder.DropTable(
                name: "CATALOG_ITEMS");
        }
    }
}
