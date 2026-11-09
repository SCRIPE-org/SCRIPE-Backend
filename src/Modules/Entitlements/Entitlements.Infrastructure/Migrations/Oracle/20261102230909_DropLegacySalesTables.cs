using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Entitlements.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class DropLegacySalesTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "LEAD_ACTIVITIES", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "LEAD_COMMUNICATION_LOGS", schema: "ENTITLEMENTS");

            migrationBuilder.DropTable(name: "PLATFORM_LEADS", schema: "ENTITLEMENTS");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PLATFORM_LEADS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PARENT_LEAD_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ASSIGNED_TO_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    BUSINESS_TYPE = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    COMPANY_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    CONTACT_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    CONVERTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CONVERTED_TO_TENANT_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    EDITION_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    EMAIL = table.Column<string>(
                        type: "VARCHAR2(320)",
                        maxLength: 320,
                        nullable: false
                    ),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MESSAGE = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    PHONE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                    PRIMARY_PRIORITY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                    REQUESTED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    SOURCE = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    STATUS = table.Column<string>(
                        type: "NVARCHAR2(20)",
                        maxLength: 20,
                        nullable: false
                    ),
                    TEAM_SIZE = table.Column<string>(
                        type: "VARCHAR2(50)",
                        maxLength: 50,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PLATFORM_LEADS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_PLATFORM_LEADS_PLATFORM_LEADS_PARENT_LEAD_ID",
                        column: x => x.PARENT_LEAD_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "PLATFORM_LEADS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "LEAD_ACTIVITIES",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEAD_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACTOR_ADMIN_ID = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    ACTOR_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: true
                    ),
                    FROM_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    NOTE = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    OCCURRED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    SUMMARY = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    TO_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    TYPE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LEAD_ACTIVITIES", x => x.ID);
                    table.ForeignKey(
                        name: "FK_LEAD_ACTIVITIES_PLATFORM_LEADS_LEAD_ID",
                        column: x => x.LEAD_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "PLATFORM_LEADS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateTable(
                name: "LEAD_COMMUNICATION_LOGS",
                schema: "ENTITLEMENTS",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    LEAD_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    BODY_HTML = table.Column<string>(
                        type: "CLOB",
                        maxLength: 100000,
                        nullable: false
                    ),
                    BODY_TEXT = table.Column<string>(
                        type: "CLOB",
                        maxLength: 8000,
                        nullable: false
                    ),
                    CREATED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    CREATED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ERROR_MESSAGE = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    MODIFIED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    MODIFIED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                    RECIPIENT_EMAIL = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    RECIPIENT_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    SENDER_ROLE = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SENT_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    SENT_BY_ADMIN_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    SENT_BY_ADMIN_NAME = table.Column<string>(
                        type: "VARCHAR2(200)",
                        maxLength: 200,
                        nullable: false
                    ),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    SUBJECT = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: false
                    ),
                    TEMPLATE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LEAD_COMMUNICATION_LOGS", x => x.ID);
                    table.ForeignKey(
                        name: "FK_LEAD_COMMUNICATION_LOGS_PLATFORM_LEADS_LEAD_ID",
                        column: x => x.LEAD_ID,
                        principalSchema: "ENTITLEMENTS",
                        principalTable: "PLATFORM_LEADS",
                        principalColumn: "ID",
                        onDelete: ReferentialAction.Restrict
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAD_ACTIVITIES_LEAD_ID_OCCURRED_AT",
                schema: "ENTITLEMENTS",
                table: "LEAD_ACTIVITIES",
                columns: new[] { "LEAD_ID", "OCCURRED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAD_COMMUNICATION_LOGS_LEAD_ID",
                schema: "ENTITLEMENTS",
                table: "LEAD_COMMUNICATION_LOGS",
                column: "LEAD_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAD_COMMUNICATION_LOGS_SENT_AT",
                schema: "ENTITLEMENTS",
                table: "LEAD_COMMUNICATION_LOGS",
                column: "SENT_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_LEAD_COMMUNICATION_LOGS_SENT_BY_ADMIN_ID",
                schema: "ENTITLEMENTS",
                table: "LEAD_COMMUNICATION_LOGS",
                column: "SENT_BY_ADMIN_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_LEADS_EMAIL",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_LEADS",
                column: "EMAIL"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_LEADS_EMAIL_COMPANY_NAME_REQUESTED_AT",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_LEADS",
                columns: new[] { "EMAIL", "COMPANY_NAME", "REQUESTED_AT" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_LEADS_PARENT_LEAD_ID",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_LEADS",
                column: "PARENT_LEAD_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_LEADS_REQUESTED_AT",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_LEADS",
                column: "REQUESTED_AT"
            );

            migrationBuilder.CreateIndex(
                name: "IX_PLATFORM_LEADS_STATUS",
                schema: "ENTITLEMENTS",
                table: "PLATFORM_LEADS",
                column: "STATUS"
            );
        }
    }
}
