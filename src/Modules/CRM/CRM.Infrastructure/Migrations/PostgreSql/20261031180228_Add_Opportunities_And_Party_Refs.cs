using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CRM.Infrastructure.Migrations.PostgreSql
{
    /// <inheritdoc />
    public partial class Add_Opportunities_And_Party_Refs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "source_code",
                schema: "crm",
                table: "crm_leads",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64
            );

            migrationBuilder.AddColumn<Guid>(
                name: "account_id",
                schema: "crm",
                table: "crm_leads",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "organization_party_id",
                schema: "crm",
                table: "crm_leads",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<Guid>(
                name: "person_party_id",
                schema: "crm",
                table: "crm_leads",
                type: "uuid",
                nullable: true
            );

            migrationBuilder.AddColumn<int>(
                name: "qualification_decision",
                schema: "crm",
                table: "crm_leads",
                type: "integer",
                nullable: true
            );

            migrationBuilder.CreateTable(
                name: "crm_account_party_refs",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    party_type_snapshot = table.Column<int>(type: "integer", nullable: false),
                    commercial_tier_code = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    preferred_currency_code = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: true
                    ),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    owner_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    commercial_notes = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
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
                    table.PrimaryKey("PK_crm_account_party_refs", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_contact_party_refs",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    person_party_id = table.Column<Guid>(type: "uuid", nullable: false),
                    primary_account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    job_title_snapshot = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    department_name = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    owner_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    commercial_notes = table.Column<string>(
                        type: "character varying(2000)",
                        maxLength: 2000,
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
                    table.PrimaryKey("PK_crm_contact_party_refs", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_opportunities",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    title = table.Column<string>(
                        type: "character varying(240)",
                        maxLength: 240,
                        nullable: false
                    ),
                    lead_id = table.Column<Guid>(type: "uuid", nullable: true),
                    account_id = table.Column<Guid>(type: "uuid", nullable: true),
                    party_id = table.Column<Guid>(type: "uuid", nullable: true),
                    pipeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stage_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stage_key = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    stage_label_en_snapshot = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    stage_label_ar_snapshot = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    pipeline_version_snapshot = table.Column<int>(type: "integer", nullable: false),
                    last_active_stage_key = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    owner_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    owner_team_id = table.Column<Guid>(type: "uuid", nullable: true),
                    deal_kind = table.Column<int>(type: "integer", nullable: false),
                    hq_outcome_kind = table.Column<int>(type: "integer", nullable: true),
                    target_existing_tenant_id = table.Column<Guid>(type: "uuid", nullable: true),
                    estimated_amount = table.Column<decimal>(
                        type: "numeric(18,2)",
                        precision: 18,
                        scale: 2,
                        nullable: false
                    ),
                    currency_code = table.Column<string>(
                        type: "character varying(3)",
                        maxLength: 3,
                        nullable: false,
                        defaultValue: "SAR"
                    ),
                    target_close_date = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    status = table.Column<int>(type: "integer", nullable: false),
                    loss_reason_code = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    competitor_name = table.Column<string>(
                        type: "character varying(160)",
                        maxLength: 160,
                        nullable: true
                    ),
                    close_notes = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
                        nullable: true
                    ),
                    approval_evidence_ref = table.Column<string>(
                        type: "character varying(512)",
                        maxLength: 512,
                        nullable: true
                    ),
                    closed_at_utc = table.Column<DateTime>(
                        type: "timestamp with time zone",
                        nullable: true
                    ),
                    closed_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    direct_create_source = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    direct_create_rationale = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    exit_checklist_json = table.Column<string>(
                        type: "character varying(4000)",
                        maxLength: 4000,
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
                    table.PrimaryKey("PK_crm_opportunities", x => x.id);
                }
            );

            migrationBuilder.CreateTable(
                name: "crm_opportunity_stage_history",
                schema: "crm",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    opportunity_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pipeline_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pipeline_version = table.Column<int>(type: "integer", nullable: false),
                    from_stage_key = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: true
                    ),
                    to_stage_key = table.Column<string>(
                        type: "character varying(64)",
                        maxLength: 64,
                        nullable: false
                    ),
                    from_stage_label_en_snapshot = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    from_stage_label_ar_snapshot = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    to_stage_label_en_snapshot = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: false
                    ),
                    to_stage_label_ar_snapshot = table.Column<string>(
                        type: "character varying(120)",
                        maxLength: 120,
                        nullable: true
                    ),
                    from_status = table.Column<int>(type: "integer", nullable: false),
                    to_status = table.Column<int>(type: "integer", nullable: false),
                    transition_kind = table.Column<int>(type: "integer", nullable: false),
                    used_stage_override = table.Column<bool>(type: "boolean", nullable: false),
                    reason = table.Column<string>(
                        type: "character varying(1000)",
                        maxLength: 1000,
                        nullable: true
                    ),
                    actor_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_at_utc = table.Column<DateTime>(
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
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crm_opportunity_stage_history", x => x.id);
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_converted_account_id",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "converted_account_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_organization_party_id",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "organization_party_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_leads_tenant_id_person_party_id",
                schema: "crm",
                table: "crm_leads",
                columns: new[] { "tenant_id", "person_party_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_party_refs_tenant_id",
                schema: "crm",
                table: "crm_account_party_refs",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_party_refs_tenant_id_owner_team_id",
                schema: "crm",
                table: "crm_account_party_refs",
                columns: new[] { "tenant_id", "owner_team_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_party_refs_tenant_id_owner_user_id",
                schema: "crm",
                table: "crm_account_party_refs",
                columns: new[] { "tenant_id", "owner_user_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_account_party_refs_tenant_id_party_id",
                schema: "crm",
                table: "crm_account_party_refs",
                columns: new[] { "tenant_id", "party_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_tenant_id",
                schema: "crm",
                table: "crm_contact_party_refs",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_tenant_id_owner_team_id",
                schema: "crm",
                table: "crm_contact_party_refs",
                columns: new[] { "tenant_id", "owner_team_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_tenant_id_owner_user_id",
                schema: "crm",
                table: "crm_contact_party_refs",
                columns: new[] { "tenant_id", "owner_user_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_tenant_id_person_party_id",
                schema: "crm",
                table: "crm_contact_party_refs",
                columns: new[] { "tenant_id", "person_party_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_contact_party_refs_tenant_id_primary_account_id",
                schema: "crm",
                table: "crm_contact_party_refs",
                columns: new[] { "tenant_id", "primary_account_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id",
                schema: "crm",
                table: "crm_opportunities",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_account_id",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "account_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_currency_code_status",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "currency_code", "status" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_lead_id",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "lead_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_owner_team_id",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "owner_team_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_owner_user_id",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "owner_user_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_party_id",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "party_id" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunities_tenant_id_status_stage_key",
                schema: "crm",
                table: "crm_opportunities",
                columns: new[] { "tenant_id", "status", "stage_key" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_tenant_id",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                column: "tenant_id"
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_tenant_id_occurred_at_utc",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                columns: new[] { "tenant_id", "occurred_at_utc" }
            );

            migrationBuilder.CreateIndex(
                name: "IX_crm_opportunity_stage_history_tenant_id_opportunity_id",
                schema: "crm",
                table: "crm_opportunity_stage_history",
                columns: new[] { "tenant_id", "opportunity_id" }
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
                name: "IX_crm_leads_tenant_id_converted_account_id",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropIndex(
                name: "IX_crm_leads_tenant_id_organization_party_id",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropIndex(
                name: "IX_crm_leads_tenant_id_person_party_id",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(name: "account_id", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(
                name: "organization_party_id",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.DropColumn(name: "person_party_id", schema: "crm", table: "crm_leads");

            migrationBuilder.DropColumn(
                name: "qualification_decision",
                schema: "crm",
                table: "crm_leads"
            );

            migrationBuilder.AlterColumn<string>(
                name: "source_code",
                schema: "crm",
                table: "crm_leads",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(64)",
                oldMaxLength: 64,
                oldNullable: true
            );
        }
    }
}
