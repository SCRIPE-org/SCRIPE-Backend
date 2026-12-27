# CRM.Application

## Overview
AstraFlow CQRS commands, queries, workflow transition engine, record-visibility/FLS guards, and entity-type discovery for CRM (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddCRMApplication` (registers `IEntityTypeCatalog` -> `CrmEntityTypeCatalog`, `IEntityExistenceChecker` -> `CrmEntityExistenceChecker`, `IWorkflowEngine` -> `UniversalWorkflowEngine`, `ICrmTenantReferenceGuard` -> `CrmTenantReferenceGuard`), `GetAssembly()`
- **Abstractions (`./Abstractions/`)**: `ICRMUnitOfWork`, `ICrmIdempotencyStore`, `ICrmRecordVisibilityPolicy`, `ICrmSportsContract`, `ICrmTenantReferenceGuard`, `IWorkflowEngine`
- **Commands & Queries (`./Commands/`, `./Queries/`)**: 142 command files and 38 query files covering leads, opportunities, accounts/contacts contact refs, pipelines/stages/rules/transitions, sales activities, manager grants, settings, overview, and reporting
- **Workflow & Services (`./Services/`, `./Authorization/`, `./Common/`)**: `UniversalWorkflowEngine` (`ValidateTransition`, `EvaluateSingle`, `FieldValueRules`, `PlaybookRules`, `PrincipalRules`, `RestrictRules`), `CrmTenantReferenceGuard`, `CrmWriteFlsGuard`, `CrmActiveGrants`, `CrmGovernanceCatalog`, `CrmIdempotencyHelper`, `CrmReferenceValidationHelper`, `PermittedExitFieldKeys`
- **DTOs & Mapping (`./DTOs/`, `./Mapping/`)**: 81 DTO files and 28 mapping files

## Invariants
- **Workflow & Transition Governance**: Pipeline stage transitions must pass `UniversalWorkflowEngine.ValidateTransition` (field value, principal, restrict, and playbook rules) and `PermittedExitFieldKeys`.
- **Write FLS & Non-Oracle Cross-Tenant Reference Guard**: `CrmWriteFlsGuard` blocks restricted-field mutation; `CrmTenantReferenceGuard` and `CrmEntityExistenceChecker` prevent cross-tenant existence leaks.
- **Feature & Permission Gating**: Enforces `CRM.Enabled`, `CRM.Pipelines.Custom`, `CRM.ManagerGrants.Enabled`, `CRM.Activities.Enabled`, and `CRM.DataImport`.
- **Zero Peer Dependencies**: References only `CRM.Domain` and `Core.Application`.

## Side Effects
- Persists CRM aggregates and domain idempotency receipts via `ICRMUnitOfWork` / `ICrmIdempotencyStore` and delegates contact-directory/task mutations through Core CRM seams (`ICrmContactDirectoryWriteFacade`, `ICrmFollowUpTaskService`).

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/CRM.Application.Tests/CRM.Application.Tests.csproj`
