using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CatalogPricing.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "catalogpricing");

            migrationBuilder.CreateTable(
                name: "catalog_items",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    category = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_catalog_items", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "inbox_messages",
                schema: "catalogpricing",
                columns: table => new
                {
                    event_id = table.Column<Guid>(type: "uuid", nullable: false),
                    handler_name = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inbox_messages", x => new { x.event_id, x.handler_name });
                }
            );

            migrationBuilder.CreateTable(
                name: "outbox_messages",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    type = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    content = table.Column<string>(type: "text", nullable: false),
                    occurred_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    processed_on = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    retry_count = table.Column<int>(type: "integer", nullable: false),
                    error = table.Column<string>(type: "text", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "price_books",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    default_currency_code = table.Column<string>(
                        type: "character(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_price_books", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "tax_categories",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    code = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    rate_percentage = table.Column<decimal>(
                        type: "numeric(9,6)",
                        precision: 9,
                        scale: 6,
                        nullable: false
                    ),
                    is_inclusive = table.Column<bool>(type: "boolean", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_tax_categories", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "price_book_versions",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    price_book_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_number = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    effective_from_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    effective_to_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    published_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    configuration_idempotency_key = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_price_book_versions", x => x.id);
                    table.ForeignKey(
                        name: "FK_price_book_versions_price_books_price_book_id",
                        column: x => x.price_book_id,
                        principalSchema: "catalogpricing",
                        principalTable: "price_books",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "offerings",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    catalog_item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(
                        type: "character varying(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    description = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    published_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    retired_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    default_currency_code = table.Column<string>(
                        type: "character(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    tax_category_id = table.Column<Guid>(type: "uuid", nullable: true),
                    pricing_unit = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_offerings", x => x.id);
                    table.ForeignKey(
                        name: "FK_offerings_catalog_items_catalog_item_id",
                        column: x => x.catalog_item_id,
                        principalSchema: "catalogpricing",
                        principalTable: "catalog_items",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_offerings_tax_categories_tax_category_id",
                        column: x => x.tax_category_id,
                        principalSchema: "catalogpricing",
                        principalTable: "tax_categories",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "customer_agreement_rates",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    offering_id = table.Column<Guid>(type: "uuid", nullable: false),
                    party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    agreement_id = table.Column<Guid>(type: "uuid", nullable: true),
                    unit_price = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    currency_code = table.Column<string>(
                        type: "character(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    effective_from_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    effective_to_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_customer_agreement_rates", x => x.id);
                    table.ForeignKey(
                        name: "FK_customer_agreement_rates_offerings_offering_id",
                        column: x => x.offering_id,
                        principalSchema: "catalogpricing",
                        principalTable: "offerings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "discount_rules",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    offering_id = table.Column<Guid>(type: "uuid", nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    stacking_policy = table.Column<int>(type: "integer", nullable: false),
                    calculation_type = table.Column<int>(type: "integer", nullable: false),
                    value = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    currency_code = table.Column<string>(
                        type: "character(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: true
                    ),
                    condition_json = table.Column<string>(type: "text", nullable: true),
                    effective_from_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    effective_to_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_discount_rules", x => x.id);
                    table.ForeignKey(
                        name: "FK_discount_rules_offerings_offering_id",
                        column: x => x.offering_id,
                        principalSchema: "catalogpricing",
                        principalTable: "offerings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "price_entries",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    price_book_version_id = table.Column<Guid>(type: "uuid", nullable: false),
                    offering_id = table.Column<Guid>(type: "uuid", nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    unit_price = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    currency_code = table.Column<string>(
                        type: "character(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_price_entries", x => x.id);
                    table.ForeignKey(
                        name: "FK_price_entries_offerings_offering_id",
                        column: x => x.offering_id,
                        principalSchema: "catalogpricing",
                        principalTable: "offerings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_price_entries_price_book_versions_price_book_version_id",
                        column: x => x.price_book_version_id,
                        principalSchema: "catalogpricing",
                        principalTable: "price_book_versions",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "price_quotes",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    quote_number = table.Column<string>(
                        type: "character varying(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    calculation_idempotency_key = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    offering_id = table.Column<Guid>(type: "uuid", nullable: false),
                    schedulable_resource_id = table.Column<Guid>(type: "uuid", nullable: true),
                    party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    requested_start_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    requested_end_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    currency_code = table.Column<string>(
                        type: "character(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    subtotal_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    discount_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    tax_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    rounding_adjustment = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    grand_total = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    expires_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_price_quotes", x => x.id);
                    table.ForeignKey(
                        name: "FK_price_quotes_offerings_offering_id",
                        column: x => x.offering_id,
                        principalSchema: "catalogpricing",
                        principalTable: "offerings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "pricing_rules",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    offering_id = table.Column<Guid>(type: "uuid", nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false),
                    condition_json = table.Column<string>(type: "text", nullable: false),
                    calculation_type = table.Column<int>(type: "integer", nullable: false),
                    stacking_policy = table.Column<int>(type: "integer", nullable: false),
                    unit_price = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    currency_code = table.Column<string>(
                        type: "character(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    effective_from_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    effective_to_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pricing_rules", x => x.id);
                    table.ForeignKey(
                        name: "FK_pricing_rules_offerings_offering_id",
                        column: x => x.offering_id,
                        principalSchema: "catalogpricing",
                        principalTable: "offerings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "resource_rental_offerings",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    offering_id = table.Column<Guid>(type: "uuid", nullable: false),
                    price_book_id = table.Column<Guid>(type: "uuid", nullable: true),
                    version = table.Column<long>(type: "bigint", nullable: false, defaultValue: 1L),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    min_duration_minutes = table.Column<int>(type: "integer", nullable: true),
                    max_duration_minutes = table.Column<int>(type: "integer", nullable: true),
                    increment_minutes = table.Column<int>(type: "integer", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_resource_rental_offerings", x => x.id);
                    table.ForeignKey(
                        name: "FK_resource_rental_offerings_offerings_offering_id",
                        column: x => x.offering_id,
                        principalSchema: "catalogpricing",
                        principalTable: "offerings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_resource_rental_offerings_price_books_price_book_id",
                        column: x => x.price_book_id,
                        principalSchema: "catalogpricing",
                        principalTable: "price_books",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "price_quote_lines",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    price_quote_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    line_type = table.Column<int>(type: "integer", nullable: false),
                    amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_price_quote_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_price_quote_lines_price_quotes_price_quote_id",
                        column: x => x.price_quote_id,
                        principalSchema: "catalogpricing",
                        principalTable: "price_quotes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "price_quote_overrides",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    price_quote_id = table.Column<Guid>(type: "uuid", nullable: false),
                    original_grand_total = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    adjustment_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    overridden_grand_total = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    reason = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    applied_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    idempotency_key = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_price_quote_overrides", x => x.id);
                    table.ForeignKey(
                        name: "FK_price_quote_overrides_price_quotes_price_quote_id",
                        column: x => x.price_quote_id,
                        principalSchema: "catalogpricing",
                        principalTable: "price_quotes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "price_snapshots",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    price_quote_id = table.Column<Guid>(type: "uuid", nullable: false),
                    offering_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reservation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resource_id = table.Column<Guid>(type: "uuid", nullable: false),
                    payer_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantity = table.Column<int>(type: "integer", nullable: false),
                    requested_start_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    requested_end_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    currency_code = table.Column<string>(
                        type: "character(3)",
                        fixedLength: true,
                        maxLength: 3,
                        nullable: false
                    ),
                    subtotal_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    discount_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    tax_amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    rounding_adjustment = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    grand_total = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    capture_idempotency_key = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    captured_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    bound_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    bound_by_actor_id = table.Column<Guid>(type: "uuid", nullable: true),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_price_snapshots", x => x.id);
                    table.ForeignKey(
                        name: "FK_price_snapshots_price_quotes_price_quote_id",
                        column: x => x.price_quote_id,
                        principalSchema: "catalogpricing",
                        principalTable: "price_quotes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "price_snapshot_lines",
                schema: "catalogpricing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    price_snapshot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    description = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    line_type = table.Column<int>(type: "integer", nullable: false),
                    amount = table.Column<decimal>(
                        type: "numeric(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    sort_order = table.Column<int>(type: "integer", nullable: false),
                    is_deleted = table.Column<bool>(type: "boolean", nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    deleted_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    deleted_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(
                        type: "character varying(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    created_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    modified_at = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    modified_by = table.Column<Guid>(type: "uuid", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_price_snapshot_lines", x => x.id);
                    table.ForeignKey(
                        name: "FK_price_snapshot_lines_price_snapshots_price_snapshot_id",
                        column: x => x.price_snapshot_id,
                        principalSchema: "catalogpricing",
                        principalTable: "price_snapshots",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_catalog_items_tenant_id",
                schema: "catalogpricing",
                table: "catalog_items",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_catalog_items_tenant_id_code",
                schema: "catalogpricing",
                table: "catalog_items",
                columns: new[] { "tenant_id", "code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_catalog_items_tenant_id_status",
                schema: "catalogpricing",
                table: "catalog_items",
                columns: new[] { "tenant_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_agreement_rates_agreement_id",
                schema: "catalogpricing",
                table: "customer_agreement_rates",
                column: "agreement_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_agreement_rates_effective_from_utc_effective_to_utc",
                schema: "catalogpricing",
                table: "customer_agreement_rates",
                columns: new[] { "effective_from_utc", "effective_to_utc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_agreement_rates_offering_id",
                schema: "catalogpricing",
                table: "customer_agreement_rates",
                column: "offering_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_agreement_rates_tenant_id",
                schema: "catalogpricing",
                table: "customer_agreement_rates",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_customer_agreement_rates_tenant_id_party_id_offering_id",
                schema: "catalogpricing",
                table: "customer_agreement_rates",
                columns: new[] { "tenant_id", "party_id", "offering_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_discount_rules_effective_from_utc_effective_to_utc",
                schema: "catalogpricing",
                table: "discount_rules",
                columns: new[] { "effective_from_utc", "effective_to_utc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_discount_rules_offering_id",
                schema: "catalogpricing",
                table: "discount_rules",
                column: "offering_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_discount_rules_tenant_id",
                schema: "catalogpricing",
                table: "discount_rules",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_discount_rules_tenant_id_offering_id_priority",
                schema: "catalogpricing",
                table: "discount_rules",
                columns: new[] { "tenant_id", "offering_id", "priority" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_catalogpricing_InboxMessages_ProcessedOn",
                schema: "catalogpricing",
                table: "inbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_offerings_catalog_item_id",
                schema: "catalogpricing",
                table: "offerings",
                column: "catalog_item_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_offerings_tax_category_id",
                schema: "catalogpricing",
                table: "offerings",
                column: "tax_category_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_offerings_tenant_id",
                schema: "catalogpricing",
                table: "offerings",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_offerings_tenant_id_catalog_item_id",
                schema: "catalogpricing",
                table: "offerings",
                columns: new[] { "tenant_id", "catalog_item_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_offerings_tenant_id_status",
                schema: "catalogpricing",
                table: "offerings",
                columns: new[] { "tenant_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_offerings_tenant_id_tax_category_id",
                schema: "catalogpricing",
                table: "offerings",
                columns: new[] { "tenant_id", "tax_category_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_catalogpricing_OutboxMessages_ProcessedOn",
                schema: "catalogpricing",
                table: "outbox_messages",
                column: "processed_on"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_book_versions_price_book_id_status_effective_from_utc~",
                schema: "catalogpricing",
                table: "price_book_versions",
                columns: new[]
                {
                    "price_book_id",
                    "status",
                    "effective_from_utc",
                    "effective_to_utc",
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_book_versions_tenant_id",
                schema: "catalogpricing",
                table: "price_book_versions",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_book_versions_tenant_id_configuration_idempotency_key",
                schema: "catalogpricing",
                table: "price_book_versions",
                columns: new[] { "tenant_id", "configuration_idempotency_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_book_versions_tenant_id_price_book_id_version_number",
                schema: "catalogpricing",
                table: "price_book_versions",
                columns: new[] { "tenant_id", "price_book_id", "version_number" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_books_tenant_id",
                schema: "catalogpricing",
                table: "price_books",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_books_tenant_id_code",
                schema: "catalogpricing",
                table: "price_books",
                columns: new[] { "tenant_id", "code" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_books_tenant_id_status",
                schema: "catalogpricing",
                table: "price_books",
                columns: new[] { "tenant_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_entries_offering_id",
                schema: "catalogpricing",
                table: "price_entries",
                column: "offering_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_entries_price_book_version_id",
                schema: "catalogpricing",
                table: "price_entries",
                column: "price_book_version_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_entries_tenant_id",
                schema: "catalogpricing",
                table: "price_entries",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_entries_tenant_id_price_book_version_id_offering_id",
                schema: "catalogpricing",
                table: "price_entries",
                columns: new[] { "tenant_id", "price_book_version_id", "offering_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quote_lines_price_quote_id_sort_order",
                schema: "catalogpricing",
                table: "price_quote_lines",
                columns: new[] { "price_quote_id", "sort_order" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quote_lines_tenant_id",
                schema: "catalogpricing",
                table: "price_quote_lines",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quote_overrides_price_quote_id",
                schema: "catalogpricing",
                table: "price_quote_overrides",
                column: "price_quote_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quote_overrides_tenant_id",
                schema: "catalogpricing",
                table: "price_quote_overrides",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quote_overrides_tenant_id_idempotency_key",
                schema: "catalogpricing",
                table: "price_quote_overrides",
                columns: new[] { "tenant_id", "idempotency_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quote_overrides_tenant_id_price_quote_id",
                schema: "catalogpricing",
                table: "price_quote_overrides",
                columns: new[] { "tenant_id", "price_quote_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quotes_expires_at_utc_status",
                schema: "catalogpricing",
                table: "price_quotes",
                columns: new[] { "expires_at_utc", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quotes_offering_id",
                schema: "catalogpricing",
                table: "price_quotes",
                column: "offering_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quotes_tenant_id",
                schema: "catalogpricing",
                table: "price_quotes",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quotes_tenant_id_calculation_idempotency_key",
                schema: "catalogpricing",
                table: "price_quotes",
                columns: new[] { "tenant_id", "calculation_idempotency_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quotes_tenant_id_party_id",
                schema: "catalogpricing",
                table: "price_quotes",
                columns: new[] { "tenant_id", "party_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quotes_tenant_id_quote_number",
                schema: "catalogpricing",
                table: "price_quotes",
                columns: new[] { "tenant_id", "quote_number" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_quotes_tenant_id_schedulable_resource_id",
                schema: "catalogpricing",
                table: "price_quotes",
                columns: new[] { "tenant_id", "schedulable_resource_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_snapshot_lines_price_snapshot_id_sort_order",
                schema: "catalogpricing",
                table: "price_snapshot_lines",
                columns: new[] { "price_snapshot_id", "sort_order" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_snapshot_lines_tenant_id",
                schema: "catalogpricing",
                table: "price_snapshot_lines",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_snapshots_price_quote_id",
                schema: "catalogpricing",
                table: "price_snapshots",
                column: "price_quote_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_snapshots_tenant_id",
                schema: "catalogpricing",
                table: "price_snapshots",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_snapshots_tenant_id_capture_idempotency_key",
                schema: "catalogpricing",
                table: "price_snapshots",
                columns: new[] { "tenant_id", "capture_idempotency_key" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_snapshots_tenant_id_reservation_id_status",
                schema: "catalogpricing",
                table: "price_snapshots",
                columns: new[] { "tenant_id", "reservation_id", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_price_snapshots_tenant_id_resource_id",
                schema: "catalogpricing",
                table: "price_snapshots",
                columns: new[] { "tenant_id", "resource_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_pricing_rules_effective_from_utc_effective_to_utc",
                schema: "catalogpricing",
                table: "pricing_rules",
                columns: new[] { "effective_from_utc", "effective_to_utc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_pricing_rules_offering_id",
                schema: "catalogpricing",
                table: "pricing_rules",
                column: "offering_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_pricing_rules_tenant_id",
                schema: "catalogpricing",
                table: "pricing_rules",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_pricing_rules_tenant_id_offering_id_priority",
                schema: "catalogpricing",
                table: "pricing_rules",
                columns: new[] { "tenant_id", "offering_id", "priority" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_resource_rental_offerings_offering_id",
                schema: "catalogpricing",
                table: "resource_rental_offerings",
                column: "offering_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_resource_rental_offerings_price_book_id",
                schema: "catalogpricing",
                table: "resource_rental_offerings",
                column: "price_book_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_resource_rental_offerings_resource_id",
                schema: "catalogpricing",
                table: "resource_rental_offerings",
                column: "resource_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_resource_rental_offerings_tenant_id",
                schema: "catalogpricing",
                table: "resource_rental_offerings",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_resource_rental_offerings_tenant_id_offering_id",
                schema: "catalogpricing",
                table: "resource_rental_offerings",
                columns: new[] { "tenant_id", "offering_id" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_resource_rental_offerings_tenant_id_price_book_id",
                schema: "catalogpricing",
                table: "resource_rental_offerings",
                columns: new[] { "tenant_id", "price_book_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_tax_categories_tenant_id",
                schema: "catalogpricing",
                table: "tax_categories",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_tax_categories_tenant_id_code",
                schema: "catalogpricing",
                table: "tax_categories",
                columns: new[] { "tenant_id", "code" },
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "customer_agreement_rates", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "discount_rules", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "inbox_messages", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "outbox_messages", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "price_entries", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "price_quote_lines", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "price_quote_overrides", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "price_snapshot_lines", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "pricing_rules", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "resource_rental_offerings", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "price_book_versions", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "price_snapshots", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "price_books", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "price_quotes", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "offerings", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "catalog_items", schema: "catalogpricing");

            migrationBuilder.DropTable(name: "tax_categories", schema: "catalogpricing");
        }
    }
}
