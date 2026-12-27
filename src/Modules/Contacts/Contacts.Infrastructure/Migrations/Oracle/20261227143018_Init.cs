using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Contacts.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            if (migrationBuilder.ActiveProvider != "Oracle.EntityFrameworkCore")
            {
                throw new System.NotSupportedException("This migration requires Oracle.");
            }

            // Prove database identity and catalog visibility separately before running any DDL.
            migrationBuilder.Sql(
                """
                DECLARE
                    v_source_owner CONSTANT VARCHAR2(128) := 'PARTYKERNEL';
                    v_owner_count NUMBER;
                    v_object_count NUMBER;
                BEGIN
                    SELECT COUNT(*) INTO v_owner_count FROM ALL_USERS
                    WHERE USERNAME = v_source_owner;

                    SELECT COUNT(*) INTO v_object_count FROM ALL_OBJECTS
                    WHERE OWNER = v_source_owner
                       OR (OWNER = 'CONTACTS' AND OBJECT_NAME IN (
                            'CONTACTS','CONTACT_POINTS','CONTACT_POINT_CREATE_RECEIPTS',
                            'MERGE_CANDIDATES','ORGANIZATION_PROFILES','ORGANIZATION_PROFILE_CREATE_RECEIPTS',
                            'PERSON_PROFILES','PERSON_PROFILE_CREATE_RECEIPTS','CONTACT_RELATIONSHIPS',
                            'CONTACT_ROLES','CONTACT_TENANT_USAGES','CONTACT_LOOKUP_SEARCH_TERMS',
                            'IDEMPOTENCY_RECEIPTS','INBOX_MESSAGES','OUTBOX_MESSAGES'
                       ));

                    IF v_owner_count > 0 OR v_object_count > 0 THEN
                        RAISE_APPLICATION_ERROR(-20201, 'Existing source owner or target objects detected. Follow docs/runbooks/contacts-oracle-schema-remap.md.');
                    END IF;
                END;
                """
            );

            migrationBuilder.EnsureSchema(
                name: "CONTACTS");

            migrationBuilder.CreateTable(
                name: "CONTACT_TENANT_USAGES",
                schema: "CONTACTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USED = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    REVISION = table.Column<int>(type: "NUMBER(10)", nullable: false),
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
                    table.PrimaryKey("PK_CONTACT_TENANT_USAGES", x => x.ID);
                    table.CheckConstraint("CK_contact_tenant_usages_used_nonnegative", "used >= 0");
                });

            migrationBuilder.CreateTable(
                name: "CONTACTS",
                schema: "CONTACTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DISPLAY_NAME = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: false),
                    LINKED_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LINKED_CUSTOMER_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(type: "RAW(16)", maxLength: 16, nullable: true),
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
                    table.PrimaryKey("PK_CONTACTS", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "CONTACTS",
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
                schema: "CONTACTS",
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
                schema: "CONTACTS",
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
                name: "CONTACT_LOOKUP_SEARCH_TERMS",
                schema: "CONTACTS",
                columns: table => new
                {
                    CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FIELD_KEY = table.Column<string>(type: "VARCHAR2(30)", maxLength: 30, nullable: false),
                    PROFILE_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TERM = table.Column<string>(type: "VARCHAR2(12)", maxLength: 12, nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONTACT_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CONTACT_LOOKUP_SEARCH_TERMS", x => new { x.CONTACT_ID, x.FIELD_KEY, x.PROFILE_VERSION, x.TERM });
                    table.ForeignKey(
                        name: "FK_CONTACT_LOOKUP_SEARCH_TERMS_CONTACTS_CONTACT_ID",
                        column: x => x.CONTACT_ID,
                        principalSchema: "CONTACTS",
                        principalTable: "CONTACTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CONTACT_POINTS",
                schema: "CONTACTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VALUE = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: false),
                    IS_PRIMARY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_CONTACT_POINTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CONTACT_POINTS_CONTACTS_CONTACT_ID",
                        column: x => x.CONTACT_ID,
                        principalSchema: "CONTACTS",
                        principalTable: "CONTACTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CONTACT_RELATIONSHIPS",
                schema: "CONTACTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SOURCE_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TARGET_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RELATIONSHIP_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VALID_FROM = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    VALID_TO = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_CONTACT_RELATIONSHIPS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CONTACT_RELATIONSHIPS_CONTACTS_SOURCE_CONTACT_ID",
                        column: x => x.SOURCE_CONTACT_ID,
                        principalSchema: "CONTACTS",
                        principalTable: "CONTACTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CONTACT_RELATIONSHIPS_CONTACTS_TARGET_CONTACT_ID",
                        column: x => x.TARGET_CONTACT_ID,
                        principalSchema: "CONTACTS",
                        principalTable: "CONTACTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "CONTACT_ROLES",
                schema: "CONTACTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VALID_FROM = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    VALID_TO = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_CONTACT_ROLES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CONTACT_ROLES_CONTACTS_CONTACT_ID",
                        column: x => x.CONTACT_ID,
                        principalSchema: "CONTACTS",
                        principalTable: "CONTACTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "MERGE_CANDIDATES",
                schema: "CONTACTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRIMARY_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DUPLICATE_CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MATCH_SCORE = table.Column<decimal>(type: "DECIMAL(18,2)", precision: 18, scale: 2, nullable: false),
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
                    table.PrimaryKey("PK_MERGE_CANDIDATES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_MERGE_CANDIDATES_CONTACTS_DUPLICATE_CONTACT_ID",
                        column: x => x.DUPLICATE_CONTACT_ID,
                        principalSchema: "CONTACTS",
                        principalTable: "CONTACTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_MERGE_CANDIDATES_CONTACTS_PRIMARY_CONTACT_ID",
                        column: x => x.PRIMARY_CONTACT_ID,
                        principalSchema: "CONTACTS",
                        principalTable: "CONTACTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ORGANIZATION_PROFILE_CREATE_RECEIPTS",
                schema: "CONTACTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    REQUEST_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_ORGANIZATION_PROFILE_CREATE_RECEIPTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ORGANIZATION_PROFILE_CREATE_RECEIPTS_CONTACTS_CONTACT_ID",
                        column: x => x.CONTACT_ID,
                        principalSchema: "CONTACTS",
                        principalTable: "CONTACTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ORGANIZATION_PROFILES",
                schema: "CONTACTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEGAL_NAME = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: false),
                    TAX_ID = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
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
                    table.PrimaryKey("PK_ORGANIZATION_PROFILES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_ORGANIZATION_PROFILES_CONTACTS_CONTACT_ID",
                        column: x => x.CONTACT_ID,
                        principalSchema: "CONTACTS",
                        principalTable: "CONTACTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PERSON_PROFILE_CREATE_RECEIPTS",
                schema: "CONTACTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    REQUEST_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_PERSON_PROFILE_CREATE_RECEIPTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PERSON_PROFILE_CREATE_RECEIPTS_CONTACTS_CONTACT_ID",
                        column: x => x.CONTACT_ID,
                        principalSchema: "CONTACTS",
                        principalTable: "CONTACTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PERSON_PROFILES",
                schema: "CONTACTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CONTACT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FULL_NAME = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    GIVEN_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    MIDDLE_NAMES = table.Column<string>(type: "VARCHAR2(300)", maxLength: 300, nullable: true),
                    FAMILY_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    FIRST_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    LAST_NAME = table.Column<string>(type: "VARCHAR2(150)", maxLength: 150, nullable: true),
                    DATE_OF_BIRTH = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_MINOR = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_PERSON_PROFILES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PERSON_PROFILES_CONTACTS_CONTACT_ID",
                        column: x => x.CONTACT_ID,
                        principalSchema: "CONTACTS",
                        principalTable: "CONTACTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "CONTACT_POINT_CREATE_RECEIPTS",
                schema: "CONTACTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    REQUEST_HASH = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: false),
                    CONTACT_POINT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_CONTACT_POINT_CREATE_RECEIPTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CONTACT_POINT_CREATE_RECEIPTS_CONTACT_POINTS_CONTACT_POINT_ID",
                        column: x => x.CONTACT_POINT_ID,
                        principalSchema: "CONTACTS",
                        principalTable: "CONTACT_POINTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_LOOKUP_SEARCH_TERMS_TENANT_ID_CONTACT_TYPE_PROFILE_VERSION_FIELD_KEY_TERM_CONTACT_ID",
                schema: "CONTACTS",
                table: "CONTACT_LOOKUP_SEARCH_TERMS",
                columns: new[] { "TENANT_ID", "CONTACT_TYPE", "PROFILE_VERSION", "FIELD_KEY", "TERM", "CONTACT_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_POINT_CREATE_RECEIPTS_CONTACT_POINT_ID",
                schema: "CONTACTS",
                table: "CONTACT_POINT_CREATE_RECEIPTS",
                column: "CONTACT_POINT_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_POINT_CREATE_RECEIPTS_TENANT_ID_KEY_HASH",
                schema: "CONTACTS",
                table: "CONTACT_POINT_CREATE_RECEIPTS",
                columns: new[] { "TENANT_ID", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_POINTS_CONTACT_ID",
                schema: "CONTACTS",
                table: "CONTACT_POINTS",
                column: "CONTACT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_POINTS_TENANT_ID",
                schema: "CONTACTS",
                table: "CONTACT_POINTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_RELATIONSHIPS_SOURCE_CONTACT_ID",
                schema: "CONTACTS",
                table: "CONTACT_RELATIONSHIPS",
                column: "SOURCE_CONTACT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_RELATIONSHIPS_TARGET_CONTACT_ID",
                schema: "CONTACTS",
                table: "CONTACT_RELATIONSHIPS",
                column: "TARGET_CONTACT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_RELATIONSHIPS_TENANT_ID",
                schema: "CONTACTS",
                table: "CONTACT_RELATIONSHIPS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_ROLES_CONTACT_ID",
                schema: "CONTACTS",
                table: "CONTACT_ROLES",
                column: "CONTACT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_ROLES_TENANT_ID",
                schema: "CONTACTS",
                table: "CONTACT_ROLES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_TENANT_USAGES_TENANT_ID",
                schema: "CONTACTS",
                table: "CONTACT_TENANT_USAGES",
                column: "TENANT_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CONTACTS_TENANT_ID",
                schema: "CONTACTS",
                table: "CONTACTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "CONTACTS",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "CONTACTS",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_CONTACTS_InboxMessages_ProcessedOn",
                schema: "CONTACTS",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_MERGE_CANDIDATES_DUPLICATE_CONTACT_ID",
                schema: "CONTACTS",
                table: "MERGE_CANDIDATES",
                column: "DUPLICATE_CONTACT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_MERGE_CANDIDATES_PRIMARY_CONTACT_ID",
                schema: "CONTACTS",
                table: "MERGE_CANDIDATES",
                column: "PRIMARY_CONTACT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_MERGE_CANDIDATES_TENANT_ID",
                schema: "CONTACTS",
                table: "MERGE_CANDIDATES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ORGANIZATION_PROFILE_CREATE_RECEIPTS_CONTACT_ID",
                schema: "CONTACTS",
                table: "ORGANIZATION_PROFILE_CREATE_RECEIPTS",
                column: "CONTACT_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ORGANIZATION_PROFILE_CREATE_RECEIPTS_TENANT_ID_KEY_HASH",
                schema: "CONTACTS",
                table: "ORGANIZATION_PROFILE_CREATE_RECEIPTS",
                columns: new[] { "TENANT_ID", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ORGANIZATION_PROFILES_CONTACT_ID",
                schema: "CONTACTS",
                table: "ORGANIZATION_PROFILES",
                column: "CONTACT_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ORGANIZATION_PROFILES_TENANT_ID",
                schema: "CONTACTS",
                table: "ORGANIZATION_PROFILES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_CONTACTS_OutboxMessages_ProcessedOn",
                schema: "CONTACTS",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_PERSON_PROFILE_CREATE_RECEIPTS_CONTACT_ID",
                schema: "CONTACTS",
                table: "PERSON_PROFILE_CREATE_RECEIPTS",
                column: "CONTACT_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PERSON_PROFILE_CREATE_RECEIPTS_TENANT_ID_KEY_HASH",
                schema: "CONTACTS",
                table: "PERSON_PROFILE_CREATE_RECEIPTS",
                columns: new[] { "TENANT_ID", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PERSON_PROFILES_CONTACT_ID",
                schema: "CONTACTS",
                table: "PERSON_PROFILES",
                column: "CONTACT_ID",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PERSON_PROFILES_TENANT_ID",
                schema: "CONTACTS",
                table: "PERSON_PROFILES",
                column: "TENANT_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            if (migrationBuilder.ActiveProvider != "Oracle.EntityFrameworkCore")
            {
                throw new System.NotSupportedException("This migration requires Oracle.");
            }

            // A maintenance window must exclude concurrent writers throughout Oracle DDL.
            migrationBuilder.Sql(
                """
                DECLARE
                    TYPE table_names IS TABLE OF VARCHAR2(128);
                    v_tables table_names;
                    v_count NUMBER;
                BEGIN
                    SELECT DISTINCT TABLE_NAME BULK COLLECT INTO v_tables
                    FROM ALL_TABLES
                    WHERE OWNER = 'CONTACTS'
                      AND TABLE_NAME IN (
                            'CONTACTS','CONTACT_POINTS','CONTACT_POINT_CREATE_RECEIPTS',
                            'MERGE_CANDIDATES','ORGANIZATION_PROFILES','ORGANIZATION_PROFILE_CREATE_RECEIPTS',
                            'PERSON_PROFILES','PERSON_PROFILE_CREATE_RECEIPTS','CONTACT_RELATIONSHIPS',
                            'CONTACT_ROLES','CONTACT_TENANT_USAGES','CONTACT_LOOKUP_SEARCH_TERMS',
                            'IDEMPOTENCY_RECEIPTS','INBOX_MESSAGES','OUTBOX_MESSAGES'
                      );

                    IF v_tables.COUNT <> 15 THEN
                        RAISE_APPLICATION_ERROR(-20202, 'Cannot verify all 15 CONTACTS tables. Refusing rollback.');
                    END IF;

                    FOR i IN 1..v_tables.COUNT LOOP
                        SELECT COUNT(*) INTO v_count FROM ALL_POLICIES
                        WHERE OBJECT_OWNER = 'CONTACTS' AND OBJECT_NAME = v_tables(i);
                        IF v_count > 0 THEN
                            RAISE_APPLICATION_ERROR(-20202, 'A CONTACTS policy may restrict visibility. Refusing rollback.');
                        END IF;
                    END LOOP;

                    FOR i IN 1..v_tables.COUNT LOOP
                        EXECUTE IMMEDIATE 'SELECT COUNT(*) FROM "CONTACTS"."' ||
                            REPLACE(v_tables(i), '"', '""') || '" WHERE ROWNUM = 1' INTO v_count;
                        IF v_count > 0 THEN
                            RAISE_APPLICATION_ERROR(-20202, 'Refusing to drop nonempty CONTACTS tables. Follow docs/runbooks/contacts-oracle-schema-remap.md.');
                        END IF;
                    END LOOP;
                END;
                """
            );

            migrationBuilder.DropTable(
                name: "CONTACT_LOOKUP_SEARCH_TERMS",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "CONTACT_POINT_CREATE_RECEIPTS",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "CONTACT_RELATIONSHIPS",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "CONTACT_ROLES",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "CONTACT_TENANT_USAGES",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "MERGE_CANDIDATES",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "ORGANIZATION_PROFILE_CREATE_RECEIPTS",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "ORGANIZATION_PROFILES",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "OUTBOX_MESSAGES",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "PERSON_PROFILE_CREATE_RECEIPTS",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "PERSON_PROFILES",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "CONTACT_POINTS",
                schema: "CONTACTS");

            migrationBuilder.DropTable(
                name: "CONTACTS",
                schema: "CONTACTS");
        }
    }
}
