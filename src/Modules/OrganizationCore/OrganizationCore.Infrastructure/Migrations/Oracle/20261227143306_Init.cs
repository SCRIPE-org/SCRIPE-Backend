using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OrganizationCore.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Init : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "ORGANIZATIONCORE");

            migrationBuilder.CreateTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "ORGANIZATIONCORE",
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
                schema: "ORGANIZATIONCORE",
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
                name: "LEGAL_ENTITIES",
                schema: "ORGANIZATIONCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    REGISTRATION_NUMBER = table.Column<string>(type: "VARCHAR2(100)", maxLength: 100, nullable: true),
                    COUNTRY = table.Column<string>(type: "VARCHAR2(2)", maxLength: 2, nullable: false),
                    DEFAULT_TIME_ZONE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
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
                    table.PrimaryKey("PK_LEGAL_ENTITIES", x => x.ID);
                });

            migrationBuilder.CreateTable(
                name: "OUTBOX_MESSAGES",
                schema: "ORGANIZATIONCORE",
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
                name: "BUSINESS_UNITS",
                schema: "ORGANIZATIONCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    LEGAL_ENTITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PARENT_BUSINESS_UNIT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_BUSINESS_UNITS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_BUSINESS_UNITS_BUSINESS_UNITS_PARENT_BUSINESS_UNIT_ID",
                        column: x => x.PARENT_BUSINESS_UNIT_ID,
                        principalSchema: "ORGANIZATIONCORE",
                        principalTable: "BUSINESS_UNITS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BUSINESS_UNITS_LEGAL_ENTITIES_LEGAL_ENTITY_ID",
                        column: x => x.LEGAL_ENTITY_ID,
                        principalSchema: "ORGANIZATIONCORE",
                        principalTable: "LEGAL_ENTITIES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BRANCHES",
                schema: "ORGANIZATIONCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NORMALIZED_SEARCH_NAME = table.Column<string>(type: "VARCHAR2(256)", maxLength: 256, nullable: true),
                    SEARCH_PROFILE_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    BUSINESS_UNIT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TIME_ZONE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
                    CANDIDATE_INDEX_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: true),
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
                    table.PrimaryKey("PK_BRANCHES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_BRANCHES_BUSINESS_UNITS_BUSINESS_UNIT_ID",
                        column: x => x.BUSINESS_UNIT_ID,
                        principalSchema: "ORGANIZATIONCORE",
                        principalTable: "BUSINESS_UNITS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BranchSearchTerms",
                schema: "ORGANIZATIONCORE",
                columns: table => new
                {
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PROFILE_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TERM = table.Column<string>(type: "VARCHAR2(12)", maxLength: 12, nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BranchSearchTerms", x => new { x.BRANCH_ID, x.PROFILE_VERSION, x.TERM });
                    table.ForeignKey(
                        name: "FK_BranchSearchTerms_BRANCHES_BRANCH_ID",
                        column: x => x.BRANCH_ID,
                        principalSchema: "ORGANIZATIONCORE",
                        principalTable: "BRANCHES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DEPARTMENTS",
                schema: "ORGANIZATIONCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    CODE = table.Column<string>(type: "VARCHAR2(50)", maxLength: 50, nullable: false),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAME_EN = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    NAME_AR = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DESCRIPTION = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PARENT_DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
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
                    table.PrimaryKey("PK_DEPARTMENTS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_DEPARTMENTS_BRANCHES_BRANCH_ID",
                        column: x => x.BRANCH_ID,
                        principalSchema: "ORGANIZATIONCORE",
                        principalTable: "BRANCHES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_DEPARTMENTS_DEPARTMENTS_PARENT_DEPARTMENT_ID",
                        column: x => x.PARENT_DEPARTMENT_ID,
                        principalSchema: "ORGANIZATIONCORE",
                        principalTable: "DEPARTMENTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SITES",
                schema: "ORGANIZATIONCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    BRANCH_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ADDRESS = table.Column<string>(type: "VARCHAR2(500)", maxLength: 500, nullable: true),
                    TIME_ZONE = table.Column<string>(type: "VARCHAR2(64)", maxLength: 64, nullable: true),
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
                    table.PrimaryKey("PK_SITES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_SITES_BRANCHES_BRANCH_ID",
                        column: x => x.BRANCH_ID,
                        principalSchema: "ORGANIZATIONCORE",
                        principalTable: "BRANCHES",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TEAMS",
                schema: "ORGANIZATIONCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NAME = table.Column<string>(type: "VARCHAR2(200)", maxLength: 200, nullable: false),
                    DEPARTMENT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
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
                    table.PrimaryKey("PK_TEAMS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TEAMS_DEPARTMENTS_DEPARTMENT_ID",
                        column: x => x.DEPARTMENT_ID,
                        principalSchema: "ORGANIZATIONCORE",
                        principalTable: "DEPARTMENTS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "TEAM_MEMBERSHIPS",
                schema: "ORGANIZATIONCORE",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TEAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAFF_MEMBER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    IS_LEAD = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    VALID_FROM_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    VALID_TO_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_TEAM_MEMBERSHIPS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_TEAM_MEMBERSHIPS_TEAMS_TEAM_ID",
                        column: x => x.TEAM_ID,
                        principalSchema: "ORGANIZATIONCORE",
                        principalTable: "TEAMS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BRANCHES_BUSINESS_UNIT_ID",
                schema: "ORGANIZATIONCORE",
                table: "BRANCHES",
                column: "BUSINESS_UNIT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_BRANCHES_TENANT_ID",
                schema: "ORGANIZATIONCORE",
                table: "BRANCHES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_BRANCHES_TENANT_ID_CANDIDATE_INDEX_VERSION",
                schema: "ORGANIZATIONCORE",
                table: "BRANCHES",
                columns: new[] { "TENANT_ID", "CANDIDATE_INDEX_VERSION" });

            migrationBuilder.CreateIndex(
                name: "IX_BRANCHES_TENANT_ID_SEARCH_PROFILE_VERSION_NORMALIZED_SEARCH_NAME",
                schema: "ORGANIZATIONCORE",
                table: "BRANCHES",
                columns: new[] { "TENANT_ID", "SEARCH_PROFILE_VERSION", "NORMALIZED_SEARCH_NAME" });

            migrationBuilder.CreateIndex(
                name: "IX_BranchSearchTerms_TENANT_ID_PROFILE_VERSION_TERM_BRANCH_ID",
                schema: "ORGANIZATIONCORE",
                table: "BranchSearchTerms",
                columns: new[] { "TENANT_ID", "PROFILE_VERSION", "TERM", "BRANCH_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_BUSINESS_UNITS_LEGAL_ENTITY_ID",
                schema: "ORGANIZATIONCORE",
                table: "BUSINESS_UNITS",
                column: "LEGAL_ENTITY_ID");

            migrationBuilder.CreateIndex(
                name: "IX_BUSINESS_UNITS_PARENT_BUSINESS_UNIT_ID",
                schema: "ORGANIZATIONCORE",
                table: "BUSINESS_UNITS",
                column: "PARENT_BUSINESS_UNIT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_BUSINESS_UNITS_TENANT_ID",
                schema: "ORGANIZATIONCORE",
                table: "BUSINESS_UNITS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_DEPARTMENTS_BRANCH_ID",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                column: "BRANCH_ID");

            migrationBuilder.CreateIndex(
                name: "IX_DEPARTMENTS_PARENT_DEPARTMENT_ID",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                column: "PARENT_DEPARTMENT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_DEPARTMENTS_TENANT_ID",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_DEPARTMENTS_TENANT_ID_CODE",
                schema: "ORGANIZATIONCORE",
                table: "DEPARTMENTS",
                columns: new[] { "TENANT_ID", "CODE" },
                unique: true,
                filter: "\"TENANT_ID\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_expires_at",
                schema: "ORGANIZATIONCORE",
                table: "IDEMPOTENCY_RECEIPTS",
                column: "EXPIRES_AT_UTC");

            migrationBuilder.CreateIndex(
                name: "IX_idemp_rcpt_ten_act_op_key",
                schema: "ORGANIZATIONCORE",
                table: "IDEMPOTENCY_RECEIPTS",
                columns: new[] { "TENANT_ID", "ACTOR_KEY", "OPERATION", "KEY_HASH" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ORGANIZATIONCORE_InboxMessages_ProcessedOn",
                schema: "ORGANIZATIONCORE",
                table: "INBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_LEGAL_ENTITIES_TENANT_ID",
                schema: "ORGANIZATIONCORE",
                table: "LEGAL_ENTITIES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ORGANIZATIONCORE_OutboxMessages_ProcessedOn",
                schema: "ORGANIZATIONCORE",
                table: "OUTBOX_MESSAGES",
                column: "PROCESSED_ON");

            migrationBuilder.CreateIndex(
                name: "IX_SITES_BRANCH_ID",
                schema: "ORGANIZATIONCORE",
                table: "SITES",
                column: "BRANCH_ID");

            migrationBuilder.CreateIndex(
                name: "IX_SITES_TENANT_ID",
                schema: "ORGANIZATIONCORE",
                table: "SITES",
                column: "TENANT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_ORG_TM_TEN_TM_ACT",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                columns: new[] { "TENANT_ID", "TEAM_ID", "IS_ACTIVE" });

            migrationBuilder.CreateIndex(
                name: "IX_ORG_TM_TEN_USR_ACT",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                columns: new[] { "TENANT_ID", "USER_ID", "IS_ACTIVE" });

            migrationBuilder.CreateIndex(
                name: "IX_TEAM_MEMBERSHIPS_IS_DELETED",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                column: "IS_DELETED");

            migrationBuilder.CreateIndex(
                name: "IX_TEAM_MEMBERSHIPS_TEAM_ID",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                column: "TEAM_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TEAM_MEMBERSHIPS_TENANT_ID_TEAM_ID",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                columns: new[] { "TENANT_ID", "TEAM_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_TEAM_MEMBERSHIPS_TENANT_ID_TEAM_ID_USER_ID",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                columns: new[] { "TENANT_ID", "TEAM_ID", "USER_ID" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TEAM_MEMBERSHIPS_TENANT_ID_USER_ID",
                schema: "ORGANIZATIONCORE",
                table: "TEAM_MEMBERSHIPS",
                columns: new[] { "TENANT_ID", "USER_ID" });

            migrationBuilder.CreateIndex(
                name: "IX_TEAMS_DEPARTMENT_ID",
                schema: "ORGANIZATIONCORE",
                table: "TEAMS",
                column: "DEPARTMENT_ID");

            migrationBuilder.CreateIndex(
                name: "IX_TEAMS_TENANT_ID",
                schema: "ORGANIZATIONCORE",
                table: "TEAMS",
                column: "TENANT_ID");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BranchSearchTerms",
                schema: "ORGANIZATIONCORE");

            migrationBuilder.DropTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "ORGANIZATIONCORE");

            migrationBuilder.DropTable(
                name: "INBOX_MESSAGES",
                schema: "ORGANIZATIONCORE");

            migrationBuilder.DropTable(
                name: "OUTBOX_MESSAGES",
                schema: "ORGANIZATIONCORE");

            migrationBuilder.DropTable(
                name: "SITES",
                schema: "ORGANIZATIONCORE");

            migrationBuilder.DropTable(
                name: "TEAM_MEMBERSHIPS",
                schema: "ORGANIZATIONCORE");

            migrationBuilder.DropTable(
                name: "TEAMS",
                schema: "ORGANIZATIONCORE");

            migrationBuilder.DropTable(
                name: "DEPARTMENTS",
                schema: "ORGANIZATIONCORE");

            migrationBuilder.DropTable(
                name: "BRANCHES",
                schema: "ORGANIZATIONCORE");

            migrationBuilder.DropTable(
                name: "BUSINESS_UNITS",
                schema: "ORGANIZATIONCORE");

            migrationBuilder.DropTable(
                name: "LEGAL_ENTITIES",
                schema: "ORGANIZATIONCORE");
        }
    }
}
