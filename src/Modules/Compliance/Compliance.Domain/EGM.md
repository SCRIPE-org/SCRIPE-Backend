# Compliance.Domain

## Overview
Domain entities, compliance enums, events, repository contracts, and Ardalis specifications for SCRIPE Compliance (`net10.0`).

## Interface
- **Entities (`./Entities/`)**: `RegulationProfile`, `ConsentPurpose`, `ConsentRecord`, `ConsentSnapshot`, `DataSubjectRequest`, `DsrStatusHistory`, `DsrModuleExecution`, `RetentionPolicy`, `RetentionExecution`, `DataInventoryItem`, `ComplianceReport`
- **Enums (`./Enums/`)**: `ComplianceEnums.cs`
- **Events (`./Events/`)**: `ComplianceEvents.cs`
- **Interfaces (`./Interfaces/`)**: `IComplianceRepositories.cs` (10 repository contracts: `IRegulationProfileRepository`, `IConsentPurposeRepository`, `IConsentRecordRepository`, `IConsentSnapshotRepository`, `IDataSubjectRequestRepository`, `IDsrModuleExecutionRepository`, `IRetentionPolicyRepository`, `IRetentionExecutionRepository`, `IDataInventoryRepository`, `IComplianceReportRepository`)
- **Specifications (`./Specifications/`)**: `ComplianceSpecifications.cs`

## Invariants
- **Consent Ledger vs. Snapshot Separation**: `ConsentRecord` and `ConsentSnapshot` carry non-nullable `Guid TenantId` (`StrictTenant`); consent history is append-only while `ConsentSnapshot` tracks latest effective consent state.
- **Global Reference vs. Inherited Policy Specs**: `RegulationProfile` and `ConsentPurpose` are platform reference tables (`PlatformGlobalWriteFenced`, no `TenantId`); `ComplianceSpecifications` evaluates `DataInventoryItem` with platform fallback (`i.TenantId == null || i.TenantId == _tenantId`, `HybridGlobalInheritedRead`).
- **Zero Peer Dependencies**: `Compliance.Domain.csproj` references only `Core.Domain.csproj`.

## Side Effects
- None (pure domain models, specifications, events, and interfaces persisted by `ComplianceDbContext`).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Compliance.Application.Tests/Compliance.Application.Tests.csproj`
