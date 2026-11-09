using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class Add_Opportunities_And_Party_Refs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "SOURCE_CODE",
                schema: "crm",
                table: "crm_leads",
                type: "VARCHAR2(64)",
                maxLength: 64,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "VARCHAR2(64)",
                oldMaxLength: 64
            );

            migrationBuilder.AddColumn<Guid>(
                name: "ACCOUNT_ID",
                schema: "crm",
                table: "crm_leads",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "ORGANIZATION_PARTY_ID",
                schema: "crm",
                table: "crm_leads",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "PERSON_PARTY_ID",
                schema: "crm",
                table: "crm_leads",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "QUALIFICATION_DECISION",
                schema: "crm",
                table: "crm_leads",
                type: "NUMBER(10)",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "crm_account_party_refs",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PARTY_TYPE_SNAPSHOT = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    COMMERCIAL_TIER_CODE = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    PREFERRED_CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    OWNER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OWNER_TEAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    COMMERCIAL_NOTES = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_crm_account_party_refs", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_contact_party_refs",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PERSON_PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRIMARY_ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    JOB_TITLE_SNAPSHOT = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    DEPARTMENT_NAME = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    OWNER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OWNER_TEAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    COMMERCIAL_NOTES = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_crm_contact_party_refs", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_opportunities",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TITLE = table.Column<string>(
                        type: "VARCHAR2(240)",
                        maxLength: 240,
                        nullable: false
                    ),
                    LEAD_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ACCOUNT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PARTY_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    PIPELINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAGE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STAGE_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    STAGE_LABEL_EN_SNAPSHOT = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    STAGE_LABEL_AR_SNAPSHOT = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    PIPELINE_VERSION_SNAPSHOT = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false
                    ),
                    LAST_ACTIVE_STAGE_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    OWNER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    OWNER_TEAM_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DEAL_KIND = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    HQ_OUTCOME_KIND = table.Column<int>(type: "NUMBER(10)", nullable: true),
                    TARGET_EXISTING_TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    ESTIMATED_AMOUNT = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(3)",
                        maxLength: 3,
                        nullable: false,
                        defaultValue: "SAR"
                    ),
                    TARGET_CLOSE_DATE = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    LOSS_REASON_CODE = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    COMPETITOR_NAME = table.Column<string>(
                        type: "VARCHAR2(160)",
                        maxLength: 160,
                        nullable: true
                    ),
                    CLOSE_NOTES = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    APPROVAL_EVIDENCE_REF = table.Column<string>(
                        type: "VARCHAR2(512)",
                        maxLength: 512,
                        nullable: true
                    ),
                    CLOSED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    CLOSED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    DIRECT_CREATE_SOURCE = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    DIRECT_CREATE_RATIONALE = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    EXIT_CHECKLIST_JSON = table.Column<string>(
                        type: "VARCHAR2(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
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
                    table.PrimaryKey("PK_crm_opportunities", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_opportunity_stage_history",
                schema: "crm",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OPPORTUNITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PIPELINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PIPELINE_VERSION = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    FROM_STAGE_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    TO_STAGE_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    FROM_STAGE_LABEL_EN_SNAPSHOT = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    FROM_STAGE_LABEL_AR_SNAPSHOT = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    TO_STAGE_LABEL_EN_SNAPSHOT = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    TO_STAGE_LABEL_AR_SNAPSHOT = table.Column<string>(
                        type: "VARCHAR2(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    FROM_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TO_STATUS = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    TRANSITION_KIND = table.Column<int>(type: "NUMBER(10)", nullable: false),
                    USED_STAGE_OVERRIDE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    REASON = table.Column<string>(
                        type: "VARCHAR2(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    ACTOR_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OCCURRED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    IS_DELETED = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    IS_ACTIVE = table.Column<bool>(type: "NUMBER(1)", nullable: false),
                    DELETED_AT = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    DELETED_BY = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    NOTES = table.Column<string>(
                        type: "VARCHAR2(500)",
                        maxLength: 500,
                        nullable: true
                    ),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_opportunity_stage_history", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_CONVERTED_ACCOUNT_ID",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "CONVERTED_ACCOUNT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_ORGANIZATION_PARTY_ID",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "ORGANIZATION_PARTY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_TENANT_ID_PERSON_PARTY_ID",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "TENANT_ID", "PERSON_PARTY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_party_refs_TENANT_ID",
                schema: "crm",
                table: "crm_account_party_refs",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_party_refs_TENANT_ID_OWNER_TEAM_ID",
                schema: "crm",
                table: "crm_account_party_refs",
                columns: new[] { "TENANT_ID", "OWNER_TEAM_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_party_refs_TENANT_ID_OWNER_USER_ID",
                schema: "crm",
                table: "crm_account_party_refs",
                columns: new[] { "TENANT_ID", "OWNER_USER_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_party_refs_TENANT_ID_PARTY_ID",
                schema: "crm",
                table: "crm_account_party_refs",
                columns: new[] { "TENANT_ID", "PARTY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_TENANT_ID",
                schema: "crm",
                table: "crm_contact_party_refs",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_TENANT_ID_OWNER_TEAM_ID",
                schema: "crm",
                table: "crm_contact_party_refs",
                columns: new[] { "TENANT_ID", "OWNER_TEAM_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_TENANT_ID_OWNER_USER_ID",
                schema: "crm",
                table: "crm_contact_party_refs",
                columns: new[] { "TENANT_ID", "OWNER_USER_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_TENANT_ID_PERSON_PARTY_ID",
                schema: "crm",
                table: "crm_contact_party_refs",
                columns: new[] { "TENANT_ID", "PERSON_PARTY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_TENANT_ID_PRIMARY_ACCOUNT_ID",
                schema: "crm",
                table: "crm_contact_party_refs",
                columns: new[] { "TENANT_ID", "PRIMARY_ACCOUNT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID",
                schema: "crm",
                table: "crm_opportunities",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_ACCOUNT_ID",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "ACCOUNT_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_CURRENCY_CODE_STATUS",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "CURRENCY_CODE", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_LEAD_ID",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "LEAD_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_OWNER_TEAM_ID",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "OWNER_TEAM_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_OWNER_USER_ID",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "OWNER_USER_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_PARTY_ID",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "PARTY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_TENANT_ID_STATUS_STAGE_KEY",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "TENANT_ID", "STATUS", "STAGE_KEY" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_TENANT_ID",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                column: "TENANT_ID"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_TENANT_ID_OCCURRED_AT_UTC",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                columns: new[] { "TENANT_ID", "OCCURRED_AT_UTC" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_TENANT_ID_OPPORTUNITY_ID",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "crm_account_party_refs", schema: "crm");

            migrationBuilder.DropTable(name: "crm_contact_party_refs", schema: "crm");

            migrationBuilder.DropTable(name: "crm_opportunities", schema: "crm");

            migrationBuilder.DropTable(name: "crm_opportunity_stage_history", schema: "crm");

            migrationBuilder.DropIndex(
                name: "IX_crm_leads_TENANT_ID_CONVERTED_ACCOUNT_ID",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropIndex(
                name: "IX_crm_leads_TENANT_ID_ORGANIZATION_PARTY_ID",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropIndex(
                name: "IX_crm_leads_TENANT_ID_PERSON_PARTY_ID",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(name: "ACCOUNT_ID", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(
                name: "ORGANIZATION_PARTY_ID",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(name: "PERSON_PARTY_ID", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(
                name: "QUALIFICATION_DECISION",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.AlterColumn<string>(
                name: "SOURCE_CODE",
                schema: "crm",
                table: "crm_leads",
                type: "VARCHAR2(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "VARCHAR2(64)",
                oldMaxLength: 64,
                oldNullable: true
            );
        }
    }
}
