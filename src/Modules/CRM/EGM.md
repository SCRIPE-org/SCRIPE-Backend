# CRM Blueprint

## System Overview
Sovereign B2B/sports commercial CRM module (`net10.0`) owning leads, opportunities, multi-pipeline stage graphs and workflow transition rules, PartyKernel-linked account/contact refs, deal contact roles, sales activities, record manager grants, tenant/user CRM settings, and batch Data Exchange providers.

## Subdirectories & System Boundaries
- **CRM.Domain**: [./CRM.Domain/EGM.md](./CRM.Domain/EGM.md) - 17 strict-tenant domain entities (`CrmLead`, `CrmOpportunity`, `CrmPipeline`, `CrmPipelineStage`, `CrmPipelineTransition`, `CrmPipelineRule`, `CrmAccountPartyRef`, `CrmContactPartyRef`, `CrmSalesActivity`, `CrmRecordManagerGrant`, `CrmIdempotencyReceipt`, etc.), lifecycle enums, canonical stage constants, and repository/scope interfaces.
- **CRM.Application**: [./CRM.Application/EGM.md](./CRM.Application/EGM.md) - 142 command files, 38 query files, `UniversalWorkflowEngine` (`IWorkflowEngine`), `CrmTenantReferenceGuard`, `CrmWriteFlsGuard`, `CrmGovernanceCatalog`, `CrmActiveGrants`, and `CrmEntityTypeCatalog`.
- **CRM.Infrastructure**: [./CRM.Infrastructure/EGM.md](./CRM.Infrastructure/EGM.md) - Multi-provider `CRMDbContext` (`"crm"` schema), `CrmRecordVisibilityPolicy`, `CrmIdempotencyStore` & `CrmIdempotencyReceiptPurger`, 5 `IEntityDataExchangeProvider` adapters + `CrmEntityLookupProvider`, `CRMSoftDeleteCleanupJob`, and 32-permission PBAC/menu/feature providers.

## Global Invariants
- **Multi-Tenant DB-RLS Isolation Contract**:
  - **Schema & DbContext**: Lowercase `"crm"` schema via `CRMDbContext` (separate `SqlServerCRMDbContext`, `PostgreSqlCRMDbContext`, `OracleCRMDbContext`) with `IncludeOutboxInMigrations = true`, `ApplyTenantFilters(modelBuilder)`, and `ApplyRowSecurityFilters(modelBuilder)` (15 entity configs compose `HasQueryFilter(e => !e.IsDeleted)` with the tenant filter; 20 mapped entities total, 20/20 RLS-protected).
  - **`StrictTenant` (17, non-nullable `Guid TenantId`)**: ALL 17 CRM domain tables — `CrmAccountPartyRef` (`crm_account_party_refs`), `CrmContactPartyRef` (`crm_contact_party_refs`), `CrmDealContactRole` (`crm_deal_contact_roles`), `CrmIdempotencyReceipt` (`crm_idempotency_receipts`), `CrmLead` (`crm_leads`), `CrmLegacyOrigin` (`crm_legacy_origins`), `CrmOpportunity` (`crm_opportunities`), `CrmOpportunityStageHistory` (`crm_opportunity_stage_history`), `CrmPartyOperationCorrelation` (`crm_party_operation_correlations`), `CrmPipeline` (`crm_pipelines`), `CrmPipelineRule` (`crm_pipeline_rules`), `CrmPipelineStage` (`crm_pipeline_stages`), `CrmPipelineTransition` (`crm_pipeline_transitions`), `CrmRecordManagerGrant` (`crm_record_manager_grants`), `CrmSalesActivity` (`crm_sales_activities`), `CrmTenantSettings` (`crm_tenant_settings`), `CrmUserPreferenceSettings` (`crm_user_preferences`) — strict `tenant_id = current_tenant_id` on `USING` and `WITH CHECK`.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Record Visibility, FLS & Permission Budget**: Enforces D4/B visibility via `CrmRecordVisibilityPolicy` + `CrmRecordManagerGrant`, write-time field-level security via `CrmWriteFlsGuard`, and exactly 32 PBAC permissions (27 HTTP + 5 polymorphic bridge; zero `read_all`).
- **Zero Peer `<ProjectReference>`**: Integrates with PartyKernel, WorkManagement, and Identity strictly through `Core.Application.Abstractions.Crm` seams (`ICrmPartyReadService`, `ICrmPartyWriteFacade`, `ICrmFollowUpTaskService`, `ICrmTenantUserLookupReader`, `ICrmTenantTeamLookupReader`).

## Global Side Effects
- Persists CRM entities, domain idempotency receipts, and transactional outbox rows in `"crm"` across SQL Server, PostgreSQL, and Oracle; exposes 5 Data Exchange providers to DataTransfer; schedules `CRMSoftDeleteCleanupJob`; registers `/api/v1/crm`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/CRM.Application.Tests/CRM.Application.Tests.csproj`
