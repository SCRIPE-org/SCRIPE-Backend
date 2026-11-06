using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CRM.Infrastructure.Persistence;

/// <summary>
/// PostgreSQL schema and table DDL assurance helpers for <see cref="CRMModuleSeeder"/>.
/// </summary>
public partial class CRMModuleSeeder
{
    /// <summary>
    /// Idempotently ensures crm.crm_tenant_settings, crm.crm_user_preferences, and crm.crm_pipelines.transitions_json exist on PostgreSQL databases.
    /// </summary>
    public static async Task EnsureSettingsTablesAsync(
        CRMDbContext context,
        ILogger? logger = null,
        CancellationToken ct = default)
    {
        if (!context.Database.IsRelational())
        {
            return;
        }

        var providerName = context.Database.ProviderName ?? string.Empty;
        if (providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            const string sqlServerDdl = """
                IF COL_LENGTH('crm.crm_pipelines', 'transitions_json') IS NULL
                BEGIN
                    ALTER TABLE [crm].[crm_pipelines] ADD [transitions_json] nvarchar(max) NULL;
                END
                """;
            try
            {
                await context.Database.ExecuteSqlRawAsync(sqlServerDdl, ct);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Could not ensure SQL Server crm_pipelines.transitions_json column: {Message}", ex.Message);
            }
            return;
        }

        if (providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase))
        {
            const string oracleDdl = """
                DECLARE
                    v_count NUMBER := 0;
                BEGIN
                    SELECT COUNT(*) INTO v_count
                    FROM USER_TAB_COLS
                    WHERE TABLE_NAME = 'CRM_PIPELINES' AND COLUMN_NAME = 'TRANSITIONS_JSON';
                    IF v_count = 0 THEN
                        EXECUTE IMMEDIATE 'ALTER TABLE "crm"."crm_pipelines" ADD ("transitions_json" CLOB NULL)';
                    END IF;
                EXCEPTION
                    WHEN OTHERS THEN NULL;
                END;
                """;
            try
            {
                await context.Database.ExecuteSqlRawAsync(oracleDdl, ct);
            }
            catch (Exception ex)
            {
                logger?.LogWarning(ex, "Could not ensure Oracle crm_pipelines.transitions_json column: {Message}", ex.Message);
            }
            return;
        }

        if (!providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        const string workflowColumnsSql = """
            CREATE SCHEMA IF NOT EXISTS crm;

            ALTER TABLE IF EXISTS crm.crm_pipelines ADD COLUMN IF NOT EXISTS version integer NOT NULL DEFAULT 1;
            ALTER TABLE IF EXISTS crm.crm_pipelines ADD COLUMN IF NOT EXISTS transitions_json text;
            ALTER TABLE IF EXISTS crm.crm_pipelines ALTER COLUMN transitions_json TYPE text;
            ALTER TABLE IF EXISTS crm.crm_pipelines ADD COLUMN IF NOT EXISTS entity_type character varying(32) NOT NULL DEFAULT 'deal';
            ALTER TABLE IF EXISTS crm.crm_pipelines ADD COLUMN IF NOT EXISTS is_default boolean NOT NULL DEFAULT true;
            ALTER TABLE IF EXISTS crm.crm_pipelines ADD COLUMN IF NOT EXISTS properties_json text;
            ALTER TABLE IF EXISTS crm.crm_pipelines ALTER COLUMN properties_json TYPE text;

            ALTER TABLE IF EXISTS crm.crm_pipeline_stages ADD COLUMN IF NOT EXISTS row_version bytea;
            ALTER TABLE IF EXISTS crm.crm_pipeline_stages ADD COLUMN IF NOT EXISTS status_category character varying(32) NOT NULL DEFAULT 'in_progress';
            ALTER TABLE IF EXISTS crm.crm_pipeline_stages ADD COLUMN IF NOT EXISTS sla_target_days integer;
            ALTER TABLE IF EXISTS crm.crm_pipeline_stages ADD COLUMN IF NOT EXISTS canvas_x integer;
            ALTER TABLE IF EXISTS crm.crm_pipeline_stages ADD COLUMN IF NOT EXISTS canvas_y integer;
            ALTER TABLE IF EXISTS crm.crm_pipeline_stages ADD COLUMN IF NOT EXISTS properties_json text;
            ALTER TABLE IF EXISTS crm.crm_pipeline_stages ALTER COLUMN properties_json TYPE text;
            ALTER TABLE IF EXISTS crm.crm_pipeline_stages ADD COLUMN IF NOT EXISTS migrated_to_stage_id uuid;
            ALTER TABLE IF EXISTS crm.crm_pipeline_stages ADD COLUMN IF NOT EXISTS trigger_deal_conversion boolean NOT NULL DEFAULT false;

            ALTER TABLE IF EXISTS crm.crm_idempotency_receipts ALTER COLUMN response_payload_json TYPE text;
            ALTER TABLE IF EXISTS crm.outbox_messages ALTER COLUMN content TYPE text;

            ALTER TABLE IF EXISTS crm.crm_leads ADD COLUMN IF NOT EXISTS pipeline_id uuid;
            ALTER TABLE IF EXISTS crm.crm_leads ADD COLUMN IF NOT EXISTS stage_id uuid;
            ALTER TABLE IF EXISTS crm.crm_leads ADD COLUMN IF NOT EXISTS stage_key character varying(64);
            ALTER TABLE IF EXISTS crm.crm_leads ADD COLUMN IF NOT EXISTS stage_label_en_snapshot character varying(120);
            ALTER TABLE IF EXISTS crm.crm_leads ADD COLUMN IF NOT EXISTS stage_label_ar_snapshot character varying(120);
            ALTER TABLE IF EXISTS crm.crm_leads ADD COLUMN IF NOT EXISTS entered_stage_at_utc timestamp with time zone;
            """;

        try
        {
            await context.Database.ExecuteSqlRawAsync(workflowColumnsSql, ct);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Could not ensure crm workflow columns: {Message}", ex.Message);
        }

        const string sql = """
            CREATE SCHEMA IF NOT EXISTS crm;

            CREATE TABLE IF NOT EXISTS crm.crm_pipeline_transitions (
                id uuid NOT NULL,
                tenant_id uuid NOT NULL,
                pipeline_id uuid NOT NULL,
                name_en character varying(120) NOT NULL,
                name_ar character varying(120),
                from_stage_keys_json character varying(1000) NOT NULL DEFAULT '["*"]',
                to_stage_key character varying(64) NOT NULL,
                direction character varying(32) NOT NULL DEFAULT 'forward',
                source_port character varying(16),
                target_port character varying(16),
                domain_event_key character varying(100) NOT NULL DEFAULT 'GenericEvent',
                triggers_json character varying(2000),
                properties_json character varying(4000),
                created_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by uuid,
                modified_at timestamp with time zone,
                modified_by uuid,
                is_deleted boolean NOT NULL DEFAULT false,
                is_active boolean NOT NULL DEFAULT true,
                deleted_at timestamp with time zone,
                deleted_by uuid,
                notes character varying(500),
                CONSTRAINT pk_crm_pipeline_transitions PRIMARY KEY (id)
            );

            CREATE TABLE IF NOT EXISTS crm.crm_pipeline_rules (
                id uuid NOT NULL,
                tenant_id uuid NOT NULL,
                transition_id uuid NOT NULL,
                category character varying(32) NOT NULL,
                rule_type_key character varying(100) NOT NULL,
                title_en character varying(200) NOT NULL,
                title_ar character varying(200),
                configuration_json character varying(4000) NOT NULL DEFAULT '{}',
                sort_order integer NOT NULL DEFAULT 1,
                created_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by uuid,
                modified_at timestamp with time zone,
                modified_by uuid,
                is_deleted boolean NOT NULL DEFAULT false,
                is_active boolean NOT NULL DEFAULT true,
                deleted_at timestamp with time zone,
                deleted_by uuid,
                notes character varying(500),
                CONSTRAINT pk_crm_pipeline_rules PRIMARY KEY (id)
            );

            CREATE TABLE IF NOT EXISTS crm.crm_deal_contact_roles (
                id uuid NOT NULL,
                tenant_id uuid NOT NULL,
                opportunity_id uuid NOT NULL,
                contact_party_id uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000',
                stakeholder_role character varying(64) NOT NULL DEFAULT 'DecisionMaker',
                is_primary boolean NOT NULL DEFAULT false,
                created_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by uuid,
                modified_at timestamp with time zone,
                modified_by uuid,
                is_deleted boolean NOT NULL DEFAULT false,
                is_active boolean NOT NULL DEFAULT true,
                deleted_at timestamp with time zone,
                deleted_by uuid,
                notes character varying(500),
                CONSTRAINT pk_crm_deal_contact_roles PRIMARY KEY (id)
            );
            ALTER TABLE IF EXISTS crm.crm_deal_contact_roles ADD COLUMN IF NOT EXISTS contact_party_id uuid NOT NULL DEFAULT '00000000-0000-0000-0000-000000000000';
            ALTER TABLE IF EXISTS crm.crm_deal_contact_roles ADD COLUMN IF NOT EXISTS stakeholder_role character varying(64) NOT NULL DEFAULT 'DecisionMaker';


            CREATE TABLE IF NOT EXISTS crm.crm_tenant_settings (
                id uuid NOT NULL,
                tenant_id uuid NOT NULL,
                base_currency_code character varying(10) NOT NULL DEFAULT 'SAR',
                default_deal_currency_code character varying(10) NOT NULL DEFAULT 'SAR',
                auto_convert_amounts_to_base boolean NOT NULL DEFAULT true,
                show_dual_currency_badges boolean NOT NULL DEFAULT true,
                allow_user_currency_override boolean NOT NULL DEFAULT true,
                snapshot_exchange_rate_on_deal_creation boolean NOT NULL DEFAULT true,
                stage_gate_strictness character varying(32) NOT NULL DEFAULT 'strict',
                require_verified_party_on_proposal boolean NOT NULL DEFAULT true,
                require_close_notes_on_win boolean NOT NULL DEFAULT true,
                default_lead_source character varying(64) NOT NULL DEFAULT 'Inbound',
                sla_lead_response_hours integer NOT NULL DEFAULT 4,
                stalled_deal_threshold_days integer NOT NULL DEFAULT 14,
                duplicate_detection_mode character varying(32) NOT NULL DEFAULT 'strict',
                lead_auto_assignment_rule character varying(32) NOT NULL DEFAULT 'round_robin',
                enable_catalog_pricing_quote_handoff boolean NOT NULL DEFAULT true,
                enable_venue_academy_commercial_handoff boolean NOT NULL DEFAULT true,
                auto_create_work_items_on_stage_move boolean NOT NULL DEFAULT true,
                default_communication_channel character varying(32) NOT NULL DEFAULT 'email',
                auto_sync_party_kernel_on_convert boolean NOT NULL DEFAULT true,
                custom_fields_config_json text,
                default_deal_view_mode character varying(32) NOT NULL DEFAULT 'Kanban',
                default_pipeline_code character varying(64) NOT NULL DEFAULT 'default',
                card_density character varying(32) NOT NULL DEFAULT 'Comfortable',
                row_version bytea,
                created_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by uuid,
                modified_at timestamp with time zone,
                modified_by uuid,
                is_deleted boolean NOT NULL DEFAULT false,
                is_active boolean NOT NULL DEFAULT true,
                deleted_at timestamp with time zone,
                deleted_by uuid,
                notes character varying(500),
                CONSTRAINT pk_crm_tenant_settings PRIMARY KEY (id)
            );

            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS modified_at timestamp with time zone;
            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS modified_by uuid;
            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS allow_user_currency_override boolean NOT NULL DEFAULT true;
            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS snapshot_exchange_rate_on_deal_creation boolean NOT NULL DEFAULT true;
            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS duplicate_detection_mode character varying(32) NOT NULL DEFAULT 'strict';
            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS lead_auto_assignment_rule character varying(32) NOT NULL DEFAULT 'round_robin';
            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS enable_catalog_pricing_quote_handoff boolean NOT NULL DEFAULT true;
            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS enable_venue_academy_commercial_handoff boolean NOT NULL DEFAULT true;
            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS auto_create_work_items_on_stage_move boolean NOT NULL DEFAULT true;
            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS default_communication_channel character varying(32) NOT NULL DEFAULT 'email';
            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS auto_sync_party_kernel_on_convert boolean NOT NULL DEFAULT true;
            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS default_deal_view_mode character varying(32) NOT NULL DEFAULT 'Kanban';
            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS default_pipeline_code character varying(64) NOT NULL DEFAULT 'default';
            ALTER TABLE crm.crm_tenant_settings ADD COLUMN IF NOT EXISTS card_density character varying(32) NOT NULL DEFAULT 'Comfortable';
            ALTER TABLE crm.crm_tenant_settings ALTER COLUMN custom_fields_config_json TYPE text;

            CREATE UNIQUE INDEX IF NOT EXISTS ix_crm_tenant_settings_tenant_id
                ON crm.crm_tenant_settings (tenant_id);

            CREATE TABLE IF NOT EXISTS crm.crm_user_preferences (
                id uuid NOT NULL,
                tenant_id uuid NOT NULL,
                user_id uuid NOT NULL,
                override_currency_code character varying(10),
                default_deal_view_mode character varying(32) NOT NULL DEFAULT 'Kanban',
                default_pipeline_code character varying(64) NOT NULL DEFAULT 'default',
                card_density character varying(32) NOT NULL DEFAULT 'Comfortable',
                auto_convert_amounts_override boolean,
                show_dual_currency_badges_override boolean,
                daily_digest_enabled boolean NOT NULL DEFAULT true,
                stage_move_notifications_enabled boolean NOT NULL DEFAULT true,
                row_version bytea,
                created_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
                created_by uuid,
                modified_at timestamp with time zone,
                modified_by uuid,
                is_deleted boolean NOT NULL DEFAULT false,
                is_active boolean NOT NULL DEFAULT true,
                deleted_at timestamp with time zone,
                deleted_by uuid,
                notes character varying(500),
                CONSTRAINT pk_crm_user_preferences PRIMARY KEY (id)
            );

            ALTER TABLE crm.crm_user_preferences ADD COLUMN IF NOT EXISTS modified_at timestamp with time zone;
            ALTER TABLE crm.crm_user_preferences ADD COLUMN IF NOT EXISTS modified_by uuid;
            ALTER TABLE crm.crm_user_preferences ADD COLUMN IF NOT EXISTS default_pipeline_code character varying(64) NOT NULL DEFAULT 'default';
            ALTER TABLE crm.crm_user_preferences ADD COLUMN IF NOT EXISTS card_density character varying(32) NOT NULL DEFAULT 'Comfortable';

            CREATE UNIQUE INDEX IF NOT EXISTS ix_crm_user_preferences_tenant_id_user_id
                ON crm.crm_user_preferences (tenant_id, user_id);
            """;

        try
        {
            await context.Database.ExecuteSqlRawAsync(sql, ct);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Could not ensure crm settings tables: {Message}", ex.Message);
        }
    }

    /// <summary>
    /// Idempotently ensures the crm.crm_sales_activities table and indexes exist on PostgreSQL databases.
    /// </summary>
    public static async Task EnsureSalesActivitiesTableAsync(
        CRMDbContext context,
        ILogger? logger = null,
        CancellationToken ct = default)
    {
        if (!context.Database.IsRelational())
        {
            return;
        }

        var providerName = context.Database.ProviderName ?? string.Empty;
        if (!providerName.Contains("Npgsql", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        const string sql = """
            CREATE SCHEMA IF NOT EXISTS crm;

            CREATE TABLE IF NOT EXISTS crm.crm_sales_activities (
                id uuid NOT NULL,
                tenant_id uuid NOT NULL,
                lead_id uuid,
                account_id uuid,
                opportunity_id uuid,
                party_id uuid,
                activity_kind integer NOT NULL,
                summary character varying(500) NOT NULL,
                body_text character varying(4000),
                metadata_json character varying(4000),
                work_item_ref_id uuid,
                communication_ref_id uuid,
                contains_pii boolean NOT NULL DEFAULT false,
                actor_user_id uuid,
                actor_display_snapshot character varying(200) NOT NULL,
                occurred_at_utc timestamp with time zone NOT NULL,
                is_deleted boolean NOT NULL DEFAULT false,
                is_active boolean NOT NULL DEFAULT true,
                deleted_at timestamp with time zone,
                deleted_by uuid,
                notes character varying(500),
                CONSTRAINT pk_crm_sales_activities PRIMARY KEY (id),
                CONSTRAINT fk_crm_sales_activities_crm_leads_lead_id FOREIGN KEY (lead_id) REFERENCES crm.crm_leads (id) ON DELETE RESTRICT,
                CONSTRAINT fk_crm_sales_activities_crm_account_party_refs_account_id FOREIGN KEY (account_id) REFERENCES crm.crm_account_party_refs (id) ON DELETE RESTRICT,
                CONSTRAINT fk_crm_sales_activities_crm_opportunities_opportunity_id FOREIGN KEY (opportunity_id) REFERENCES crm.crm_opportunities (id) ON DELETE RESTRICT
            );

            CREATE INDEX IF NOT EXISTS ix_crm_sales_activities_tenant_id ON crm.crm_sales_activities (tenant_id);
            CREATE INDEX IF NOT EXISTS ix_crm_sales_activities_tenant_id_lead_id ON crm.crm_sales_activities (tenant_id, lead_id);
            CREATE INDEX IF NOT EXISTS ix_crm_sales_activities_tenant_id_account_id ON crm.crm_sales_activities (tenant_id, account_id);
            CREATE INDEX IF NOT EXISTS ix_crm_sales_activities_tenant_id_opportunity_id ON crm.crm_sales_activities (tenant_id, opportunity_id);
            CREATE INDEX IF NOT EXISTS ix_crm_sales_activities_tenant_id_occurred_at_utc ON crm.crm_sales_activities (tenant_id, occurred_at_utc);
            """;

        try
        {
            await context.Database.ExecuteSqlRawAsync(sql, ct);
        }
        catch (Exception ex)
        {
            logger?.LogWarning(ex, "Could not ensure crm.crm_sales_activities schema/table: {Message}", ex.Message);
        }
    }
}
