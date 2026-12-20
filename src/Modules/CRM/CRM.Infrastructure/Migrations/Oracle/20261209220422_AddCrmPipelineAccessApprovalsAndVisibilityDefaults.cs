using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.Oracle
{
    /// <inheritdoc />
    public partial class AddCrmPipelineAccessApprovalsAndVisibilityDefaults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(name: "CRM");

            migrationBuilder.RenameTable(
                name: "OUTBOX_MESSAGES",
                schema: "crm",
                newName: "OUTBOX_MESSAGES",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "INBOX_MESSAGES",
                schema: "crm",
                newName: "INBOX_MESSAGES",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "crm",
                newName: "IDEMPOTENCY_RECEIPTS",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_user_preferences",
                schema: "crm",
                newName: "crm_user_preferences",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_tenant_settings",
                schema: "crm",
                newName: "crm_tenant_settings",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_sales_activities",
                schema: "crm",
                newName: "crm_sales_activities",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_record_manager_grants",
                schema: "crm",
                newName: "crm_record_manager_grants",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_pipelines",
                schema: "crm",
                newName: "crm_pipelines",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_pipeline_transitions",
                schema: "crm",
                newName: "crm_pipeline_transitions",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_pipeline_stages",
                schema: "crm",
                newName: "crm_pipeline_stages",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_pipeline_rules",
                schema: "crm",
                newName: "crm_pipeline_rules",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_party_operation_correlations",
                schema: "crm",
                newName: "crm_party_operation_correlations",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_opportunity_stage_history",
                schema: "crm",
                newName: "crm_opportunity_stage_history",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_opportunities",
                schema: "crm",
                newName: "crm_opportunities",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_legacy_origins",
                schema: "crm",
                newName: "crm_legacy_origins",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_leads",
                schema: "crm",
                newName: "crm_leads",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_idempotency_receipts",
                schema: "crm",
                newName: "crm_idempotency_receipts",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_deal_contact_roles",
                schema: "crm",
                newName: "crm_deal_contact_roles",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_contact_party_refs",
                schema: "crm",
                newName: "crm_contact_party_refs",
                newSchema: "CRM"
            );

            migrationBuilder.RenameTable(
                name: "crm_account_party_refs",
                schema: "crm",
                newName: "crm_account_party_refs",
                newSchema: "CRM"
            );

            migrationBuilder.RenameIndex(
                name: "IX_crm_OutboxMessages_ProcessedOn",
                schema: "CRM",
                table: "OUTBOX_MESSAGES",
                newName: "IX_CRM_OutboxMessages_ProcessedOn"
            );

            migrationBuilder.RenameIndex(
                name: "IX_crm_InboxMessages_ProcessedOn",
                schema: "CRM",
                table: "INBOX_MESSAGES",
                newName: "IX_CRM_InboxMessages_ProcessedOn"
            );

            migrationBuilder.AddColumn<string>(
                name: "ACCOUNT_VISIBILITY_DEFAULT",
                schema: "CRM",
                table: "crm_tenant_settings",
                type: "VARCHAR2(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "team"
            );

            migrationBuilder.AddColumn<string>(
                name: "ACTIVITY_VISIBILITY_DEFAULT",
                schema: "CRM",
                table: "crm_tenant_settings",
                type: "VARCHAR2(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "team"
            );

            migrationBuilder.AddColumn<string>(
                name: "CONTACT_VISIBILITY_DEFAULT",
                schema: "CRM",
                table: "crm_tenant_settings",
                type: "VARCHAR2(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "team"
            );

            migrationBuilder.AddColumn<Guid>(
                name: "DEFAULT_INBOUND_TEAM_ID",
                schema: "CRM",
                table: "crm_tenant_settings",
                type: "RAW(16)",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "LEAD_VISIBILITY_DEFAULT",
                schema: "CRM",
                table: "crm_tenant_settings",
                type: "VARCHAR2(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "own"
            );

            migrationBuilder.AddColumn<string>(
                name: "OPPORTUNITY_VISIBILITY_DEFAULT",
                schema: "CRM",
                table: "crm_tenant_settings",
                type: "VARCHAR2(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "own"
            );

            migrationBuilder.AddColumn<int>(
                name: "ACCESS_MODE",
                schema: "CRM",
                table: "crm_pipelines",
                type: "NUMBER(10)",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.CreateTable(
                name: "crm_approval_decisions",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    OPPORTUNITY_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PIPELINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    TRANSITION_ID = table.Column<Guid>(type: "RAW(16)", nullable: true),
                    FROM_STAGE_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    TO_STAGE_KEY = table.Column<string>(
                        type: "VARCHAR2(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    ROLE_KEY = table.Column<string>(
                        type: "VARCHAR2(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    APPROVER_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    STATUS = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false,
                        defaultValue: 1
                    ),
                    AMOUNT_SNAPSHOT = table.Column<decimal>(
                        type: "DECIMAL(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    CURRENCY_CODE = table.Column<string>(
                        type: "VARCHAR2(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    DECISION_NOTES = table.Column<string>(
                        type: "VARCHAR2(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    PAYLOAD_HASH = table.Column<string>(
                        type: "VARCHAR2(128)",
                        maxLength: 128,
                        nullable: true
                    ),
                    DECIDED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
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
                    table.PrimaryKey("PK_crm_approval_decisions", x => x.ID);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_pipeline_access",
                schema: "CRM",
                columns: table => new
                {
                    ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    TENANT_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PIPELINE_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    PRINCIPAL_KIND = table.Column<string>(
                        type: "VARCHAR2(16)",
                        maxLength: 16,
                        nullable: false
                    ),
                    PRINCIPAL_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    ACCESS_LEVEL = table.Column<int>(
                        type: "NUMBER(10)",
                        nullable: false,
                        defaultValue: 1
                    ),
                    GRANTED_BY_USER_ID = table.Column<Guid>(type: "RAW(16)", nullable: false),
                    GRANTED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: false),
                    EXPIRES_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
                    REVOKED_AT_UTC = table.Column<DateTime>(type: "TIMESTAMP", nullable: true),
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
                    table.PrimaryKey("PK_crm_pipeline_access", x => x.ID);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_approval_decisions_TENANT_ID_OPPORTUNITY_ID",
                schema: "CRM",
                table: "crm_approval_decisions",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_approval_decisions_TENANT_ID_OPPORTUNITY_ID_TO_STAGE_KEY_STATUS",
                schema: "CRM",
                table: "crm_approval_decisions",
                columns: new[] { "TENANT_ID", "OPPORTUNITY_ID", "TO_STAGE_KEY", "STATUS" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_access_TENANT_ID_PIPELINE_ID",
                schema: "CRM",
                table: "crm_pipeline_access",
                columns: new[] { "TENANT_ID", "PIPELINE_ID" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_access_TENANT_ID_PRINCIPAL_KIND_PRINCIPAL_ID_PIPELINE_ID",
                schema: "CRM",
                table: "crm_pipeline_access",
                columns: new[] { "TENANT_ID", "PRINCIPAL_KIND", "PRINCIPAL_ID", "PIPELINE_ID" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "crm_approval_decisions", schema: "CRM");

            migrationBuilder.DropTable(name: "crm_pipeline_access", schema: "CRM");

            migrationBuilder.DropColumn(
                name: "ACCOUNT_VISIBILITY_DEFAULT",
                schema: "CRM",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "ACTIVITY_VISIBILITY_DEFAULT",
                schema: "CRM",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "CONTACT_VISIBILITY_DEFAULT",
                schema: "CRM",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "DEFAULT_INBOUND_TEAM_ID",
                schema: "CRM",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "LEAD_VISIBILITY_DEFAULT",
                schema: "CRM",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "OPPORTUNITY_VISIBILITY_DEFAULT",
                schema: "CRM",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(name: "ACCESS_MODE", schema: "CRM", table: "crm_pipelines");

            migrationBuilder.EnsureSchema(name: "crm");

            migrationBuilder.RenameTable(
                name: "OUTBOX_MESSAGES",
                schema: "CRM",
                newName: "OUTBOX_MESSAGES",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "INBOX_MESSAGES",
                schema: "CRM",
                newName: "INBOX_MESSAGES",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "IDEMPOTENCY_RECEIPTS",
                schema: "CRM",
                newName: "IDEMPOTENCY_RECEIPTS",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_user_preferences",
                schema: "CRM",
                newName: "crm_user_preferences",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_tenant_settings",
                schema: "CRM",
                newName: "crm_tenant_settings",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_sales_activities",
                schema: "CRM",
                newName: "crm_sales_activities",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_record_manager_grants",
                schema: "CRM",
                newName: "crm_record_manager_grants",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_pipelines",
                schema: "CRM",
                newName: "crm_pipelines",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_pipeline_transitions",
                schema: "CRM",
                newName: "crm_pipeline_transitions",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_pipeline_stages",
                schema: "CRM",
                newName: "crm_pipeline_stages",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_pipeline_rules",
                schema: "CRM",
                newName: "crm_pipeline_rules",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_party_operation_correlations",
                schema: "CRM",
                newName: "crm_party_operation_correlations",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_opportunity_stage_history",
                schema: "CRM",
                newName: "crm_opportunity_stage_history",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_opportunities",
                schema: "CRM",
                newName: "crm_opportunities",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_legacy_origins",
                schema: "CRM",
                newName: "crm_legacy_origins",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_leads",
                schema: "CRM",
                newName: "crm_leads",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_idempotency_receipts",
                schema: "CRM",
                newName: "crm_idempotency_receipts",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_deal_contact_roles",
                schema: "CRM",
                newName: "crm_deal_contact_roles",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_contact_party_refs",
                schema: "CRM",
                newName: "crm_contact_party_refs",
                newSchema: "crm"
            );

            migrationBuilder.RenameTable(
                name: "crm_account_party_refs",
                schema: "CRM",
                newName: "crm_account_party_refs",
                newSchema: "crm"
            );

            migrationBuilder.RenameIndex(
                name: "IX_CRM_OutboxMessages_ProcessedOn",
                schema: "crm",
                table: "OUTBOX_MESSAGES",
                newName: "IX_crm_OutboxMessages_ProcessedOn"
            );

            migrationBuilder.RenameIndex(
                name: "IX_CRM_InboxMessages_ProcessedOn",
                schema: "crm",
                table: "INBOX_MESSAGES",
                newName: "IX_crm_InboxMessages_ProcessedOn"
            );
        }
    }
}
