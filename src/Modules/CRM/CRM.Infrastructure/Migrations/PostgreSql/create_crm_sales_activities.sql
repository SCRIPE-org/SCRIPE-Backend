-- SCRIPE-739: CRM Sales Activities table migration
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
