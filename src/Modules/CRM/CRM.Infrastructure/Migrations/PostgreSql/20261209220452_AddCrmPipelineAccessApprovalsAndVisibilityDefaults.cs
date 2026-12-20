using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class AddCrmPipelineAccessApprovalsAndVisibilityDefaults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "account_visibility_default",
                schema: "crm",
                table: "crm_tenant_settings",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "team"
            );

            migrationBuilder.AddColumn<string>(
                name: "activity_visibility_default",
                schema: "crm",
                table: "crm_tenant_settings",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "team"
            );

            migrationBuilder.AddColumn<string>(
                name: "contact_visibility_default",
                schema: "crm",
                table: "crm_tenant_settings",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "team"
            );

            migrationBuilder.AddColumn<Guid>(
                name: "default_inbound_team_id",
                schema: "crm",
                table: "crm_tenant_settings",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<string>(
                name: "lead_visibility_default",
                schema: "crm",
                table: "crm_tenant_settings",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "own"
            );

            migrationBuilder.AddColumn<string>(
                name: "opportunity_visibility_default",
                schema: "crm",
                table: "crm_tenant_settings",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "own"
            );

            migrationBuilder.AddColumn<int>(
                name: "access_mode",
                schema: "crm",
                table: "crm_pipelines",
                type: "integer",
                nullable: false,
                defaultValue: 0
            );

            migrationBuilder.CreateTable(
                name: "crm_approval_decisions",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    opportunity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pipeline_id = table.Column<Guid>(type: "uuid", nullable: true),
                    transition_id = table.Column<Guid>(type: "uuid", nullable: true),
                    from_stage_key = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    to_stage_key = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    role_key = table.Column<string>(
                        type: "character varying(100)",
                        maxLength: 100,
                        nullable: false
                    ),
                    approver_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    amount_snapshot = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    currency_code = table.Column<string>(
                        type: "character varying(10)",
                        maxLength: 10,
                        nullable: false
                    ),
                    decision_notes = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
                        nullable: true
                    ),
                    payload_hash = table.Column<string>(
                        type: "character varying(128)",
                        maxLength: 128,
                        nullable: true
                    ),
                    decided_at_utc = table.Column<DateTime>(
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
                    table.PrimaryKey("PK_crm_approval_decisions", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_pipeline_access",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pipeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                    principal_kind = table.Column<string>(
                        type: "character varying(16)",
                        maxLength: 16,
                        nullable: false
                    ),
                    principal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    access_level = table.Column<int>(
                        type: "integer",
                        nullable: false,
                        defaultValue: 1
                    ),
                    granted_by_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    granted_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: false
                    ),
                    expires_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    revoked_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    row_version = table.Column<byte[]>(
                        type: "bytea",
                        maxLength: 16,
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
                    table.PrimaryKey("PK_crm_pipeline_access", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_approval_decisions_tenant_id_opportunity_id",
                schema: "crm",
                table: "crm_approval_decisions",
                columns: new[] { "tenant_id", "opportunity_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_approval_decisions_tenant_id_opportunity_id_to_stage_ke~",
                schema: "crm",
                table: "crm_approval_decisions",
                columns: new[] { "tenant_id", "opportunity_id", "to_stage_key", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_access_tenant_id_pipeline_id",
                schema: "crm",
                table: "crm_pipeline_access",
                columns: new[] { "tenant_id", "pipeline_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_pipeline_access_tenant_id_principal_kind_principal_id_p~",
                schema: "crm",
                table: "crm_pipeline_access",
                columns: new[] { "tenant_id", "principal_kind", "principal_id", "pipeline_id" }
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "crm_approval_decisions", schema: "crm");

            migrationBuilder.DropTable(name: "crm_pipeline_access", schema: "crm");

            migrationBuilder.DropColumn(
                name: "account_visibility_default",
                schema: "crm",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "activity_visibility_default",
                schema: "crm",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "contact_visibility_default",
                schema: "crm",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "default_inbound_team_id",
                schema: "crm",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "lead_visibility_default",
                schema: "crm",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(
                name: "opportunity_visibility_default",
                schema: "crm",
                table: "crm_tenant_settings"
            );

            migrationBuilder.DropColumn(name: "access_mode", schema: "crm", table: "crm_pipelines");
        }
    }
}
