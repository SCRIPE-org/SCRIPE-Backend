# CRM.Domain

## Overview
Strict-tenant domain aggregates, pipeline/lead/opportunity lifecycle enums, canonical stage constants, and repository contracts for SCRIPE CRM (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `CrmLead` (`CrmLead.cs`, `CrmLead.Behavior.cs`, `CrmLead.Transitions.cs`), `CrmOpportunity`, `CrmOpportunityStageHistory`, `CrmAccountContactRef`, `CrmPersonContactRef`, `CrmDealContactRole`, `CrmPipeline`, `CrmPipelineStage`, `CrmPipelineTransition`, `CrmPipelineRule`, `CrmRecordManagerGrant`, `CrmSalesActivity`, `CrmIdempotencyReceipt`, `CrmContactOperationCorrelation`, `CrmLegacyOrigin`, `CrmTenantSettings`, `CrmUserPreferenceSettings`
- **Enums (`./Enums/`)**: `LeadStatus`, `OpportunityStatus`, `OpportunityStageTransitionKind`, `CanonicalActiveStageKey`, `DealKind`, `HqOutcomeKind`, `QualificationDecision`, `SalesActivityKind`, `CrmGrantEntityType`, `ManagerGrantScopeKind`, `ContactTypeSnapshot`
- **Constants (`./Constants/`)**: `CanonicalStageLocales`, `DefaultStageKeys`
- **Interfaces (`./Interfaces/`)**: `ICrmLeadRepository`, `ICrmOpportunityRepository`, `ICrmAccountContactRefRepository`, `ICrmPersonContactRefRepository`, `ICrmPipelineRepository`, `ICrmContactOperationCorrelationRepository`, `ICrmSalesActivityRepository`, `ICrmSettingsRepository`, `ICrmScopedRecord`

## Invariants
- **Universal Strict Tenant Ownership**: Every one of the 17 CRM domain entities carries a non-nullable `Guid TenantId` (`StrictTenant`); no CRM entity permits global/null tenant ownership.
- **Explicit State Transitions & Scoped Records**: Lead/opportunity transitions are guarded by domain transition methods (`CrmLead.Transitions.cs`) and `ICrmScopedRecord` contracts feed visibility evaluation.
- **Zero Peer Dependencies**: `CRM.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models, constants, and repository interfaces persisted by `CRMDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/CRM.Application.Tests/CRM.Application.Tests.csproj`
