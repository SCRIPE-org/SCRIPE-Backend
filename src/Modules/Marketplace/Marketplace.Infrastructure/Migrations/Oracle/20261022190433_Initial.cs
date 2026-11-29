using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Marketplace.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "MARKETPLACE");

            migrationBuilder.CreateTable(
                name: "APP_CATEGORIES",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME_EN = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    NAME_AR = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    SLUG = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    ICON = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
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
                    table.PrimaryKey("PK_APP_CATEGORIES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "DEVELOPER_PROFILES",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DEVELOPER_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    WEBSITE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    SUPPORT_EMAIL = table.Column<string>(
                        type: "VARCHAR2(255)",
                        maxLength: 255,
                        nullable: false
                    ),
                    BIO = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: false
                    ),
                    IS_VERIFIED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    STRIPE_CONNECT_ACCOUNT_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    COMMISSION_RATE_OVERRIDE = table.Column<decimal>(
                        type: "DECIMAL(5,4)",
                        precision: 5,
                        scale: 4,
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
                    table.PrimaryKey("PK_DEVELOPER_PROFILES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "MARKETPLACE",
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
                name: "MARKETPLACE_COMMISSION_SETTINGS",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GLOBAL_COMMISSION_RATE = table.Column<decimal>(
                        type: "decimal(5,4)",
                        precision: 5,
                        scale: 4,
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
                    table.PrimaryKey("PK_MARKETPLACE_COMMISSION_SETTINGS", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "MARKETPLACE",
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
                name: "APP_LISTINGS",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DEVELOPER_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    TAGLINE = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    DESCRIPTION = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: false
                    ),
                    ICON_URL = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    VERSION = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    IS_PUBLISHED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_FEATURED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    WITHDRAWAL_REASON = table.Column<string>(type: "CLOB", nullable: true),
                    AVERAGE_RATING = table.Column<decimal>(
                        type: "DECIMAL(3,2)",
                        precision: 3,
                        scale: 2,
                        nullable: false
                    ),
                    REVIEW_COUNT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_INSTALLS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    ACTIVE_INSTALLS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_APP_LISTINGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_APP_LISTINGS_DEVELOPER_PROFILES_DEVELOPER_PROFILE_ID",
                        column: x => x.DEVELOPER_PROFILE_ID,
                        principalSchema: "MARKETPLACE",
                        principalTable: "DEVELOPER_PROFILES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "DEVELOPER_PAYOUTS",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DEVELOPER_PROFILE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GROSS_AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    COMMISSION_RATE = table.Column<decimal>(
                        type: "DECIMAL(5,4)",
                        precision: 5,
                        scale: 4,
                        nullable: false
                    ),
                    COMMISSION_AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CURRENCY = table.Column<string>(
                        type: "VARCHAR2(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    PERIOD_START = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    PERIOD_END = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    STRIPE_TRANSFER_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    CONCURRENCY_STAMP = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_DEVELOPER_PAYOUTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DEVELOPER_PAYOUTS_DEVELOPER_PROFILES_DEVELOPER_PROFILE_ID",
                        column: x => x.DEVELOPER_PROFILE_ID,
                        principalSchema: "MARKETPLACE",
                        principalTable: "DEVELOPER_PROFILES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "APP_CATEGORY_MAPPINGS",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APP_LISTING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APP_CATEGORY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_APP_CATEGORY_MAPPINGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_APP_CATEGORY_MAPPINGS_APP_CATEGORIES_APP_CATEGORY_ID",
                        column: x => x.APP_CATEGORY_ID,
                        principalSchema: "MARKETPLACE",
                        principalTable: "APP_CATEGORIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                    table.ForeignKey(
                        name: "FK_APP_CATEGORY_MAPPINGS_APP_LISTINGS_APP_LISTING_ID",
                        column: x => x.APP_LISTING_ID,
                        principalSchema: "MARKETPLACE",
                        principalTable: "APP_LISTINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "APP_INSTALL_COUNTS",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APP_LISTING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    NET_INSTALLS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TOTAL_ACTIVE_INSTALLS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_APP_INSTALL_COUNTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_APP_INSTALL_COUNTS_APP_LISTINGS_APP_LISTING_ID",
                        column: x => x.APP_LISTING_ID,
                        principalSchema: "MARKETPLACE",
                        principalTable: "APP_LISTINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "APP_PRICINGS",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APP_LISTING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    MODEL = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    PRICE = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CURRENCY = table.Column<string>(
                        type: "VARCHAR2(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    TRIAL_DAYS = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_APP_PRICINGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_APP_PRICINGS_APP_LISTINGS_APP_LISTING_ID",
                        column: x => x.APP_LISTING_ID,
                        principalSchema: "MARKETPLACE",
                        principalTable: "APP_LISTINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "APP_PURCHASES",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APP_LISTING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PURCHASE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    AMOUNT_PAID = table.Column<decimal>(
                        type: "DECIMAL(18,4)",
                        precision: 18,
                        scale: 4,
                        nullable: false
                    ),
                    CURRENCY = table.Column<string>(
                        type: "VARCHAR2(3)",
                        maxLength: 3,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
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
                    table.PrimaryKey("PK_APP_PURCHASES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_APP_PURCHASES_APP_LISTINGS_APP_LISTING_ID",
                        column: x => x.APP_LISTING_ID,
                        principalSchema: "MARKETPLACE",
                        principalTable: "APP_LISTINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "APP_REVIEWS",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APP_LISTING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RATING = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TITLE = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    CONTENT = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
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
                    table.PrimaryKey("PK_APP_REVIEWS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_APP_REVIEWS_APP_LISTINGS_APP_LISTING_ID",
                        column: x => x.APP_LISTING_ID,
                        principalSchema: "MARKETPLACE",
                        principalTable: "APP_LISTINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "APP_SCREENSHOTS",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APP_LISTING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    IMAGE_URL = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: false
                    ),
                    CAPTION = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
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
                    table.PrimaryKey("PK_APP_SCREENSHOTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_APP_SCREENSHOTS_APP_LISTINGS_APP_LISTING_ID",
                        column: x => x.APP_LISTING_ID,
                        principalSchema: "MARKETPLACE",
                        principalTable: "APP_LISTINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "APP_SUBMISSIONS",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APP_LISTING_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PLUGIN_VERSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    SUBMITTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    REVIEWED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_APP_SUBMISSIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_APP_SUBMISSIONS_APP_LISTINGS_APP_LISTING_ID",
                        column: x => x.APP_LISTING_ID,
                        principalSchema: "MARKETPLACE",
                        principalTable: "APP_LISTINGS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "APP_REVIEW_REPLIES",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APP_REVIEW_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    CONTENT = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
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
                    table.PrimaryKey("PK_APP_REVIEW_REPLIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_APP_REVIEW_REPLIES_APP_REVIEWS_APP_REVIEW_ID",
                        column: x => x.APP_REVIEW_ID,
                        principalSchema: "MARKETPLACE",
                        principalTable: "APP_REVIEWS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "APP_REVIEW_TASKS",
                schema: "MARKETPLACE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    APP_SUBMISSION_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ASSIGNED_TO_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(50)",
                        maxLength: 50,
                        nullable: false
                    ),
                    FEEDBACK = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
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
                    table.PrimaryKey("PK_APP_REVIEW_TASKS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_APP_REVIEW_TASKS_APP_SUBMISSIONS_APP_SUBMISSION_ID",
                        column: x => x.APP_SUBMISSION_ID,
                        principalSchema: "MARKETPLACE",
                        principalTable: "APP_SUBMISSIONS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_APP_CATEGORIES_SLUG",
                schema: "MARKETPLACE",
                table: "APP_CATEGORIES",
                column: "SLUG",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_APP_CATEGORY_MAPPINGS_APP_CATEGORY_ID",
                schema: "MARKETPLACE",
                table: "APP_CATEGORY_MAPPINGS",
                column: "APP_CATEGORY_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_APP_CATEGORY_MAPPINGS_APP_LISTING_ID_APP_CATEGORY_ID",
                schema: "MARKETPLACE",
                table: "APP_CATEGORY_MAPPINGS",
                columns: new[] { "APP_LISTING_ID", "APP_CATEGORY_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_APP_INSTALL_COUNTS_APP_LISTING_ID",
                schema: "MARKETPLACE",
                table: "APP_INSTALL_COUNTS",
                column: "APP_LISTING_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_APP_LISTINGS_DEVELOPER_PROFILE_ID",
                schema: "MARKETPLACE",
                table: "APP_LISTINGS",
                column: "DEVELOPER_PROFILE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_APP_LISTINGS_PLUGIN_ID",
                schema: "MARKETPLACE",
                table: "APP_LISTINGS",
                column: "PLUGIN_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_APP_PRICINGS_APP_LISTING_ID",
                schema: "MARKETPLACE",
                table: "APP_PRICINGS",
                column: "APP_LISTING_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_APP_PURCHASES_APP_LISTING_ID",
                schema: "MARKETPLACE",
                table: "APP_PURCHASES",
                column: "APP_LISTING_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_AppPurchases_TenantId_AppListingId",
                schema: "MARKETPLACE",
                table: "APP_PURCHASES",
                columns: new[] { "TENANT_ID", "APP_LISTING_ID" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_APP_REVIEW_REPLIES_APP_REVIEW_ID",
                schema: "MARKETPLACE",
                table: "APP_REVIEW_REPLIES",
                column: "APP_REVIEW_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_APP_REVIEW_TASKS_APP_SUBMISSION_ID",
                schema: "MARKETPLACE",
                table: "APP_REVIEW_TASKS",
                column: "APP_SUBMISSION_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_APP_REVIEWS_APP_LISTING_ID",
                schema: "MARKETPLACE",
                table: "APP_REVIEWS",
                column: "APP_LISTING_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_APP_SCREENSHOTS_APP_LISTING_ID",
                schema: "MARKETPLACE",
                table: "APP_SCREENSHOTS",
                column: "APP_LISTING_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_APP_SUBMISSIONS_APP_LISTING_ID",
                schema: "MARKETPLACE",
                table: "APP_SUBMISSIONS",
                column: "APP_LISTING_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DEVELOPER_PAYOUTS_DEVELOPER_PROFILE_ID",
                schema: "MARKETPLACE",
                table: "DEVELOPER_PAYOUTS",
                column: "DEVELOPER_PROFILE_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_DEVELOPER_PROFILES_TENANT_ID",
                schema: "MARKETPLACE",
                table: "DEVELOPER_PROFILES",
                column: "TENANT_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_MARKETPLACE_InboxMessages_ProcessedOn",
                schema: "MARKETPLACE",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MARKETPLACE_OutboxMessages_ProcessedOn",
                schema: "MARKETPLACE",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "APP_CATEGORY_MAPPINGS", schema: "MARKETPLACE");

            migrationBuilder.DropTable(name: "APP_INSTALL_COUNTS", schema: "MARKETPLACE");

            migrationBuilder.DropTable(name: "APP_PRICINGS", schema: "MARKETPLACE");

            migrationBuilder.DropTable(name: "APP_PURCHASES", schema: "MARKETPLACE");

            migrationBuilder.DropTable(name: "APP_REVIEW_REPLIES", schema: "MARKETPLACE");

            migrationBuilder.DropTable(name: "APP_REVIEW_TASKS", schema: "MARKETPLACE");

            migrationBuilder.DropTable(name: "APP_SCREENSHOTS", schema: "MARKETPLACE");

            migrationBuilder.DropTable(name: "DEVELOPER_PAYOUTS", schema: "MARKETPLACE");

            migrationBuilder.DropTable(name: "INBOX_MESSAGES", schema: "MARKETPLACE");

            migrationBuilder.DropTable(
                name: "MARKETPLACE_COMMISSION_SETTINGS",
                schema: "MARKETPLACE"
            );

            migrationBuilder.DropTable(name: "OUTBOX_MESSAGES", schema: "MARKETPLACE");

            migrationBuilder.DropTable(name: "APP_CATEGORIES", schema: "MARKETPLACE");

            migrationBuilder.DropTable(name: "APP_REVIEWS", schema: "MARKETPLACE");

            migrationBuilder.DropTable(name: "APP_SUBMISSIONS", schema: "MARKETPLACE");

            migrationBuilder.DropTable(name: "APP_LISTINGS", schema: "MARKETPLACE");

            migrationBuilder.DropTable(name: "DEVELOPER_PROFILES", schema: "MARKETPLACE");
        }
    }
}
