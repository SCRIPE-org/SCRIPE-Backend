using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PartyKernel.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "PARTYKERNEL");

            migrationBuilder.CreateTable(
                name: "INBOX_MESSAGES",
                schema: "PARTYKERNEL",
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
                schema: "PARTYKERNEL",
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
                name: "PARTIES",
                schema: "PARTYKERNEL",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    DISPLAY_NAME = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    LINKED_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    LINKED_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ROW_VERSION = table.Column<byte[]>(
                        type: "RAW(16)",
                        maxLength: 16,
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
                    table.PrimaryKey("PK_PARTIES", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "PARTY_TENANT_USAGES",
                schema: "PARTYKERNEL",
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
                    table.PrimaryKey("PK_PARTY_TENANT_USAGES", x => x.ID);
                    table.CheckConstraint("CK_party_tenant_usages_used_nonnegative", "used >= 0");
                }
            );

            migrationBuilder.CreateTable(
                name: "CONTACT_POINTS",
                schema: "PARTYKERNEL",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VALUE = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    IS_PRIMARY = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_CONTACT_POINTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CONTACT_POINTS_PARTIES_PARTY_ID",
                        column: x => x.PARTY_ID,
                        principalSchema: "PARTYKERNEL",
                        principalTable: "PARTIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "MERGE_CANDIDATES",
                schema: "PARTYKERNEL",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PRIMARY_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    DUPLICATE_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    MATCH_SCORE = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    REASON = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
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
                    table.PrimaryKey("PK_MERGE_CANDIDATES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_MERGE_CANDIDATES_PARTIES_DUPLICATE_PARTY_ID",
                        column: x => x.DUPLICATE_PARTY_ID,
                        principalSchema: "PARTYKERNEL",
                        principalTable: "PARTIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_MERGE_CANDIDATES_PARTIES_PRIMARY_PARTY_ID",
                        column: x => x.PRIMARY_PARTY_ID,
                        principalSchema: "PARTYKERNEL",
                        principalTable: "PARTIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PARTY_ORGANIZATION_CREATE_RECEIPTS",
                schema: "PARTYKERNEL",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    REQUEST_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_PARTY_ORGANIZATION_CREATE_RECEIPTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PARTY_ORGANIZATION_CREATE_RECEIPTS_PARTIES_PARTY_ID",
                        column: x => x.PARTY_ID,
                        principalSchema: "PARTYKERNEL",
                        principalTable: "PARTIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PARTY_ORGANIZATIONS",
                schema: "PARTYKERNEL",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEGAL_NAME = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: false
                    ),
                    TAX_ID = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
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
                    table.PrimaryKey("PK_PARTY_ORGANIZATIONS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PARTY_ORGANIZATIONS_PARTIES_PARTY_ID",
                        column: x => x.PARTY_ID,
                        principalSchema: "PARTYKERNEL",
                        principalTable: "PARTIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PARTY_PEOPLE",
                schema: "PARTYKERNEL",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    FULL_NAME = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    GIVEN_NAME = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    MIDDLE_NAMES = table.Column<string>(
                        type: "VARCHAR2(300)",
                        maxLength: 300,
                        nullable: true
                    ),
                    FAMILY_NAME = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    FIRST_NAME = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    LAST_NAME = table.Column<string>(
                        type: "VARCHAR2(150)",
                        maxLength: 150,
                        nullable: true
                    ),
                    DATE_OF_BIRTH = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    IS_MINOR = table.Column<bool>(type: "NUMBER(1)", nullable: false),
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
                    table.PrimaryKey("PK_PARTY_PEOPLE", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PARTY_PEOPLE_PARTIES_PARTY_ID",
                        column: x => x.PARTY_ID,
                        principalSchema: "PARTYKERNEL",
                        principalTable: "PARTIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PARTY_PERSON_CREATE_RECEIPTS",
                schema: "PARTYKERNEL",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    REQUEST_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_PARTY_PERSON_CREATE_RECEIPTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PARTY_PERSON_CREATE_RECEIPTS_PARTIES_PARTY_ID",
                        column: x => x.PARTY_ID,
                        principalSchema: "PARTYKERNEL",
                        principalTable: "PARTIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PARTY_RELATIONSHIPS",
                schema: "PARTYKERNEL",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    SOURCE_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TARGET_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    RELATIONSHIP_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VALID_FROM = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    VALID_TO = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_PARTY_RELATIONSHIPS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PARTY_RELATIONSHIPS_PARTIES_SOURCE_PARTY_ID",
                        column: x => x.SOURCE_PARTY_ID,
                        principalSchema: "PARTYKERNEL",
                        principalTable: "PARTIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                    table.ForeignKey(
                        name: "FK_PARTY_RELATIONSHIPS_PARTIES_TARGET_PARTY_ID",
                        column: x => x.TARGET_PARTY_ID,
                        principalSchema: "PARTYKERNEL",
                        principalTable: "PARTIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "PARTY_ROLES",
                schema: "PARTYKERNEL",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ROLE_TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    VALID_FROM = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    VALID_TO = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_PARTY_ROLES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PARTY_ROLES_PARTIES_PARTY_ID",
                        column: x => x.PARTY_ID,
                        principalSchema: "PARTYKERNEL",
                        principalTable: "PARTIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "CONTACT_POINT_CREATE_RECEIPTS",
                schema: "PARTYKERNEL",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    KEY_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    REQUEST_HASH = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    CONTACT_POINT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_CONTACT_POINT_CREATE_RECEIPTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_CONTACT_POINT_CREATE_RECEIPTS_CONTACT_POINTS_CONTACT_POINT_ID",
                        column: x => x.CONTACT_POINT_ID,
                        principalSchema: "PARTYKERNEL",
                        principalTable: "CONTACT_POINTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_POINT_CREATE_RECEIPTS_CONTACT_POINT_ID",
                schema: "PARTYKERNEL",
                table: "CONTACT_POINT_CREATE_RECEIPTS",
                column: "CONTACT_POINT_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_POINT_CREATE_RECEIPTS_TENANT_ID_KEY_HASH",
                schema: "PARTYKERNEL",
                table: "CONTACT_POINT_CREATE_RECEIPTS",
                columns: new[] { "TENANT_ID", "KEY_HASH" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_POINTS_PARTY_ID",
                schema: "PARTYKERNEL",
                table: "CONTACT_POINTS",
                column: "PARTY_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_CONTACT_POINTS_TENANT_ID",
                schema: "PARTYKERNEL",
                table: "CONTACT_POINTS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTYKERNEL_InboxMessages_ProcessedOn",
                schema: "PARTYKERNEL",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MERGE_CANDIDATES_DUPLICATE_PARTY_ID",
                schema: "PARTYKERNEL",
                table: "MERGE_CANDIDATES",
                column: "DUPLICATE_PARTY_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MERGE_CANDIDATES_PRIMARY_PARTY_ID",
                schema: "PARTYKERNEL",
                table: "MERGE_CANDIDATES",
                column: "PRIMARY_PARTY_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_MERGE_CANDIDATES_TENANT_ID",
                schema: "PARTYKERNEL",
                table: "MERGE_CANDIDATES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTYKERNEL_OutboxMessages_ProcessedOn",
                schema: "PARTYKERNEL",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTIES_TENANT_ID",
                schema: "PARTYKERNEL",
                table: "PARTIES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_ORGANIZATION_CREATE_RECEIPTS_PARTY_ID",
                schema: "PARTYKERNEL",
                table: "PARTY_ORGANIZATION_CREATE_RECEIPTS",
                column: "PARTY_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_ORGANIZATION_CREATE_RECEIPTS_TENANT_ID_KEY_HASH",
                schema: "PARTYKERNEL",
                table: "PARTY_ORGANIZATION_CREATE_RECEIPTS",
                columns: new[] { "TENANT_ID", "KEY_HASH" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_ORGANIZATIONS_PARTY_ID",
                schema: "PARTYKERNEL",
                table: "PARTY_ORGANIZATIONS",
                column: "PARTY_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_ORGANIZATIONS_TENANT_ID",
                schema: "PARTYKERNEL",
                table: "PARTY_ORGANIZATIONS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_PEOPLE_PARTY_ID",
                schema: "PARTYKERNEL",
                table: "PARTY_PEOPLE",
                column: "PARTY_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_PEOPLE_TENANT_ID",
                schema: "PARTYKERNEL",
                table: "PARTY_PEOPLE",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_PERSON_CREATE_RECEIPTS_PARTY_ID",
                schema: "PARTYKERNEL",
                table: "PARTY_PERSON_CREATE_RECEIPTS",
                column: "PARTY_ID",
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_PERSON_CREATE_RECEIPTS_TENANT_ID_KEY_HASH",
                schema: "PARTYKERNEL",
                table: "PARTY_PERSON_CREATE_RECEIPTS",
                columns: new[] { "TENANT_ID", "KEY_HASH" },
                unique: true
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_RELATIONSHIPS_SOURCE_PARTY_ID",
                schema: "PARTYKERNEL",
                table: "PARTY_RELATIONSHIPS",
                column: "SOURCE_PARTY_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_RELATIONSHIPS_TARGET_PARTY_ID",
                schema: "PARTYKERNEL",
                table: "PARTY_RELATIONSHIPS",
                column: "TARGET_PARTY_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_RELATIONSHIPS_TENANT_ID",
                schema: "PARTYKERNEL",
                table: "PARTY_RELATIONSHIPS",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_ROLES_PARTY_ID",
                schema: "PARTYKERNEL",
                table: "PARTY_ROLES",
                column: "PARTY_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_ROLES_TENANT_ID",
                schema: "PARTYKERNEL",
                table: "PARTY_ROLES",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PARTY_TENANT_USAGES_TENANT_ID",
                schema: "PARTYKERNEL",
                table: "PARTY_TENANT_USAGES",
                column: "TENANT_ID",
                unique: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CONTACT_POINT_CREATE_RECEIPTS",
                schema: "PARTYKERNEL"
            );

            migrationBuilder.DropTable(name: "INBOX_MESSAGES", schema: "PARTYKERNEL");

            migrationBuilder.DropTable(name: "MERGE_CANDIDATES", schema: "PARTYKERNEL");

            migrationBuilder.DropTable(name: "OUTBOX_MESSAGES", schema: "PARTYKERNEL");

            migrationBuilder.DropTable(
                name: "PARTY_ORGANIZATION_CREATE_RECEIPTS",
                schema: "PARTYKERNEL"
            );

            migrationBuilder.DropTable(name: "PARTY_ORGANIZATIONS", schema: "PARTYKERNEL");

            migrationBuilder.DropTable(name: "PARTY_PEOPLE", schema: "PARTYKERNEL");

            migrationBuilder.DropTable(name: "PARTY_PERSON_CREATE_RECEIPTS", schema: "PARTYKERNEL");

            migrationBuilder.DropTable(name: "PARTY_RELATIONSHIPS", schema: "PARTYKERNEL");

            migrationBuilder.DropTable(name: "PARTY_ROLES", schema: "PARTYKERNEL");

            migrationBuilder.DropTable(name: "PARTY_TENANT_USAGES", schema: "PARTYKERNEL");

            migrationBuilder.DropTable(name: "CONTACT_POINTS", schema: "PARTYKERNEL");

            migrationBuilder.DropTable(name: "PARTIES", schema: "PARTYKERNEL");
        }
    }
}
