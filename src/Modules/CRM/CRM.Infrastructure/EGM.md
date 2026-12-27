# CRM.Infrastructure

## Overview
Multi-provider EF Core persistence (`crm` schema), D4/B record visibility policy, domain idempotency store and purger, 5 batch Data Exchange providers, fallback seams, seeders, and PBAC/menu/feature providers for CRM.

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddCRMModule(IServiceCollection, IConfiguration)` — registers `AddCRMApplication`, multi-provider `CRMDbContext` (`SqlServerCRMDbContext`, `OracleCRMDbContext`, `PostgreSqlCRMDbContext`), `AddOutboxProcessing<CRMDbContext>()`, 8 repositories + `ICRMUnitOfWork`, `ICrmRecordVisibilityPolicy` -> `CrmRecordVisibilityPolicy`, `ICrmSportsContract` -> `CrmSportsContract` (optional `ISportsCoreContract?` gated on `SportsCore.Enabled`, returning `crm.sportsCapabilityDisabled` when absent/disabled), `ICrmIdempotencyStore` -> `CrmIdempotencyStore`, `IIdempotencyReceiptPurger` -> `CrmIdempotencyReceiptPurger`, `TryAddScoped` isolated-test fallbacks (`FallbackCrmContactService`, `FallbackCrmFollowUpTaskService`, `FallbackCrmTenantUserLookupReader`, `FallbackCrmTenantTeamLookupReader`), `CRMSoftDeleteCleanupJob` (`IAutoRegisteredJob`), `CRMModuleRegistration` (`/api/v1/crm`), `CRMModuleSeeder`, `CRMDevDataSeeder`, `CRMPermissionProvider` (32 permissions), `CRMMenuProvider`, `CRMFeatureProvider`, `IEntityLookupProvider` -> `CrmEntityLookupProvider`, and 5 `IEntityDataExchangeProvider` adapters (Leads, Accounts, Contacts, Opportunities, Activities)
- **Persistence (`./Persistence/`)**: `CRMDbContext` (`ModuleName = "CRM"`, `Schema = "crm"`, `IncludeOutboxInMigrations = true`, `ApplyTenantFilters`, `ApplyRowSecurityFilters`), separate provider subclasses (`SqlServerCRMDbContext`, `PostgreSqlCRMDbContext`, `OracleCRMDbContext`) + factories, 17 domain `DbSet`s, entity configurations, repositories, seeders
- **Data Exchange (`./DataExchange/`)**: 38 files implementing batch import/export and natural-key lookup providers for Leads, Accounts, Contacts, Opportunities, and Activities

## Invariants
- **Multi-Tenant DB-RLS Isolation Contract (`crm` schema, `CRMDbContext`, 22/22 RLS-protected)**:
  - **`StrictTenant` (19, non-nullable `Guid TenantId`)**: `CrmAccountContactRef` (`crm_account_contact_refs`), `CrmApprovalDecision` (`crm_approval_decisions`), `CrmPersonContactRef` (`crm_person_contact_refs`), `CrmDealContactRole` (`crm_deal_contact_roles`), `CrmIdempotencyReceipt` (`crm_idempotency_receipts`), `CrmLead` (`crm_leads`), `CrmLegacyOrigin` (`crm_legacy_origins`), `CrmOpportunity` (`crm_opportunities`), `CrmOpportunityStageHistory` (`crm_opportunity_stage_history`), `CrmContactOperationCorrelation` (`crm_contact_operation_correlations`), `CrmPipeline` (`crm_pipelines`), `CrmPipelineAccess` (`crm_pipeline_accesses`), `CrmPipelineRule` (`crm_pipeline_rules`), `CrmPipelineStage` (`crm_pipeline_stages`), `CrmPipelineTransition` (`crm_pipeline_transitions`), `CrmRecordManagerGrant` (`crm_record_manager_grants`), `CrmSalesActivity` (`crm_sales_activities`), `CrmTenantSettings` (`crm_tenant_settings`), `CrmUserPreferenceSettings` (`crm_user_preferences`) — strict `tenant_id = current_tenant_id` on `USING` and `WITH CHECK`; 15 entity configs compose `!e.IsDeleted` with `ApplyTenantFilters`.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel). Note: `CRMDbContext` invokes `ApplyRowSecurityFilters(modelBuilder)` while record visibility is enforced by `CrmRecordVisibilityPolicy`.
- **Idempotency Receipt Lifecycle**: CRM registers `CrmIdempotencyStore` + `CrmIdempotencyReceiptPurger` (`IIdempotencyReceiptPurger`) for its domain receipt table (`crm_idempotency_receipts`).
- **Zero Peer `<ProjectReference>`**: References only `CRM.Application` and `Core.Infrastructure`.

## Side Effects
- Executes EF migrations and mutations in `"crm"` across SQL Server, PostgreSQL, and Oracle; participates in DataTransfer batch import/export pipelines; purges expired idempotency receipts and soft-deleted rows via `CRMSoftDeleteCleanupJob`.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
