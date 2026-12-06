# Compliance.Application

## Overview
AstraFlow CQRS commands, queries, FluentValidation validators, export redaction helpers, and cross-module webhook/entity-type catalogs for Compliance (`net10.0`).

## Interface
- **DI Registration (`./DependencyInjection.cs`)**: `AddComplianceApplication` (registers `IWebhookEventCatalog` -> `ComplianceWebhookEventCatalog`, `IEntityTypeCatalog` -> `ComplianceEntityTypeCatalog`, `IEntityExistenceChecker` -> `ComplianceEntityExistenceChecker`), `GetAssembly()`
- **Abstractions (`./Abstractions/`)**: `IComplianceUnitOfWork`
- **Commands (`./Commands/`)**: 55 command/handler files across `Consent/`, `DataInventory/`, `Dsr/`, `Regulations/`, `Reports/`, `Retention/`
- **Queries (`./Queries/`)**: 28 query/handler files across `Consent/`, `Dashboard/`, `DataInventory/`, `Dsr/`, `Regulations/`, `Reports/`, `Retention/`
- **Validators (`./Validators/`)**: `ComplianceReportValidators`, `ConsentValidators`, `DataInventoryValidators`, `DsrValidators`, `RegulationValidators`, `RetentionPolicyValidators`
- **Helpers & Services (`./Common/`, `./Services/`)**: `ComplianceTenantScopeHelper`, `ComplianceReportExportRedactionHelper`, `ComplianceEntityExistenceChecker`
- **Catalogs**: `ComplianceEntityTypeCatalog`, `ComplianceWebhookEventCatalog`

## Invariants
- **Feature & Tenant Scope Discipline**: Operations gate on `Compliance.Enabled` and sub-feature flags (`Compliance.DataSubjectRequests.Enabled`, `Compliance.DataRetention.Enabled`, `Compliance.ConsentManagement.Enabled`, `Compliance.AuditTrail.Enabled`, `Compliance.Dsr.Enabled`, `Compliance.Reports.Enabled`) and resolve tenant scope via `ComplianceTenantScopeHelper`.
- **Export Redaction Safety**: Compliance report exports pass through `ComplianceReportExportRedactionHelper` before emission.
- **Zero Peer Dependencies**: References only `Compliance.Domain` and `Core.Application`.

## Side Effects
- Persists consent, DSR, retention, regulation, data inventory, and report mutations through `IComplianceUnitOfWork` and emits outbox/webhook domain events.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Compliance.Application.Tests/Compliance.Application.Tests.csproj`
