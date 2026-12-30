# CRM Blueprint

## System Overview
Sovereign B2B/sports commercial CRM module (`net10.0`) owning leads, opportunities, multi-pipeline stage graphs and workflow transition rules, Contacts-linked account/contact refs (keeping `/api/v1/crm/contacts` & `CrmPersonContactRef` strictly separate from canonical `/api/v1/contacts`), deal contact roles, sales activities, record manager grants, tenant/user CRM settings, and batch Data Exchange providers.

## Subdirectories & System Boundaries
- **CRM.Domain**: [./CRM.Domain/EGM.md](./CRM.Domain/EGM.md) - 19 strict-tenant domain entities (`CrmLead`, `CrmOpportunity`, `CrmPipeline`, `CrmPipelineAccess`, `CrmApprovalDecision`, `CrmPipelineStage`, `CrmPipelineTransition`, `CrmPipelineRule`, `CrmAccountContactRef`, `CrmPersonContactRef`, `CrmSalesActivity`, `CrmRecordManagerGrant`, `CrmIdempotencyReceipt`, etc.), lifecycle enums, canonical stage constants, and repository/scope interfaces.
- **CRM.Application**: [./CRM.Application/EGM.md](./CRM.Application/EGM.md) - CQRS commands/queries, `UniversalWorkflowEngine` (`IWorkflowEngine` with `pipe_role` approval queues, threshold validation, and payload-bound decisions), `CrmViewNarrowingComposer`, `CrmTenantReferenceGuard`, `CrmWriteFlsGuard`, `CrmGovernanceCatalog`, `CrmActiveGrants`, and `CrmEntityTypeCatalog`.
- **CRM.Infrastructure**: [./CRM.Infrastructure/EGM.md](./CRM.Infrastructure/EGM.md) - Multi-provider `CRMDbContext` (`"crm"` schema), `CrmRecordVisibilityPolicy` (Bound-Grant OWD + Pipeline ACLs + Team/Reporting scopes), `CrmIdempotencyStore` & `CrmIdempotencyReceiptPurger`, SQL-aggregated `CrmReportsQueryService`, 5 `IEntityDataExchangeProvider` adapters + `CrmEntityLookupProvider`, `CRMSoftDeleteCleanupJob`, and PBAC/menu/feature providers.

## Global Invariants
- **Multi-Tenant DB-RLS Isolation Contract**:
  - **Schema & DbContext**: Lowercase `"crm"` schema via `CRMDbContext` (separate `SqlServerCRMDbContext`, `PostgreSqlCRMDbContext`, `OracleCRMDbContext`) with `IncludeOutboxInMigrations = true`, `ApplyTenantFilters(modelBuilder)` (22 mapped entities total, 22/22 RLS-protected across all 3 providers).
  - **`StrictTenant` (19, non-nullable `Guid TenantId`)**: ALL 19 CRM domain tables — `CrmAccountContactRef` (`crm_account_contact_refs`), `CrmApprovalDecision` (`crm_approval_decisions`), `CrmPersonContactRef` (`crm_person_contact_refs`), `CrmDealContactRole` (`crm_deal_contact_roles`), `CrmIdempotencyReceipt` (`crm_idempotency_receipts`), `CrmLead` (`crm_leads`), `CrmLegacyOrigin` (`crm_legacy_origins`), `CrmOpportunity` (`crm_opportunities`), `CrmOpportunityStageHistory` (`crm_opportunity_stage_history`), `CrmContactOperationCorrelation` (`crm_contact_operation_correlations`), `CrmPipeline` (`crm_pipelines`), `CrmPipelineAccess` (`crm_pipeline_accesses`), `CrmPipelineRule` (`crm_pipeline_rules`), `CrmPipelineStage` (`crm_pipeline_stages`), `CrmPipelineTransition` (`crm_pipeline_transitions`), `CrmRecordManagerGrant` (`crm_record_manager_grants`), `CrmSalesActivity` (`crm_sales_activities`), `CrmTenantSettings` (`crm_tenant_settings`), `CrmUserPreferenceSettings` (`crm_user_preferences`) — strict `tenant_id = current_tenant_id` on `USING` and `WITH CHECK`.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Bound-Grant Record Visibility, Pipeline ACLs, FLS & Ownership Custody (`ADR-044`, `ADR-045`)**: Enforces Private OWD by default (`D4/B-v2`) with explicit per-action `CrmRecordVisibilityPolicy` evaluation (`Own`, `Team`, `ManagedTeams`, `DirectReports`, `ReportingTree`, `Branch`, `Department`, `TenantAll`), mandatory `CrmPipelineAccess` Standard/Restricted ACLs, `CrmRecordManagerGrant` delegations, `LeadsController.Lifecycle` unassigned claim (`crm.leads.triage_unassigned`), `AssignOwner` danger-action 5-char audit reason, and `CrmWriteFlsGuard` write-time FLS. Separates mutable custody (`OwnerUserId`/`OwnerTeamId`) from `AuditableEntity.CreatedBy`.
- **Zero Peer `<ProjectReference>`**: Integrates with Contacts, CatalogPricing, WorkManagement, OrganizationCore, Hrms, and Identity strictly through `Core.Application.Abstractions` (`ICrmContactDirectoryReadService`, `ICrmContactDirectoryWriteFacade`, `ICatalogQuoteLookupReader`, `ICrmFollowUpTaskService`, `ITeamMembershipReader`, `IStaffReader`).

## Global Side Effects
- Persists CRM entities, domain idempotency receipts, and transactional outbox rows in `"crm"` across SQL Server, PostgreSQL, and Oracle; exposes 5 Data Exchange providers to DataTransfer; schedules `CRMSoftDeleteCleanupJob`; registers `/api/v1/crm`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/CRM.Application.Tests/CRM.Application.Tests.csproj`
