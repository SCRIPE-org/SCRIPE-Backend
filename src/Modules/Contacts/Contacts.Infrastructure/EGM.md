# PartyKernel.Infrastructure

## Overview
Multi-provider EF Core persistence (`partykernel` schema with live search-term synchronization), cross-module Party/CRM contracts, batch deduplication and provisioning engines, Data Exchange providers, seeders, and cleanup jobs (`net10.0`).

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddPartyKernelModule(IServiceCollection, IConfiguration)` — registers `AddPartyKernelApplication`, multi-provider `PartyKernelDbContext` (`SqlServerPartyKernelDbContext`, `OraclePartyKernelDbContext`, `PostgreSqlPartyKernelDbContext`), `AddOutboxProcessing<PartyKernelDbContext>()`, `AddModuleReceiptContext<PartyKernelDbContext>("PartyKernel")`, `IPartyKernelUnitOfWork`, 10 repositories, reader/store implementations (`PartyTenantUsageStore`, `PartyIdentityAuditReader`, `PartyContactLookupReader`, `PartyEntityLookupReader`), cross-module contracts (`IPartyReader` -> `PartyReader`, `IPartyKernelContract` -> `PartyKernelContract`, `ICrmPartyReadService` -> `CrmPartyReadService`, `ICrmPartyWriteFacade` -> `CrmPartyWriteFacade`), 3 `IEntityDataExchangeProvider` implementations (`PartyPersonDataExchangeProvider`, `PartyOrganizationDataExchangeProvider`, `PartyContactPointDataExchangeProvider`), `PartyKernelSoftDeleteCleanupJob`, `PartyKernelModuleRegistration` (`/api/v1/party-kernel`), `PartyKernelModuleSeeder`, `PartyKernelDevDataSeeder`, `PartyKernelPermissionProvider`, `PartyKernelMenuProvider`, `PartyKernelFeatureProvider`
- **Persistence (`./Persistence/`)**: `PartyKernelDbContext` (schema `"partykernel"`, `IncludeOutboxInMigrations = true`, `ApplyTenantFilters`, `SynchronizePartyLookupSearchTermsAsync`, `BackfillPartyLookupSearchTermsAsync`), `PartyLookupSearchTerm` & `PartyLookupSearchCandidateTerms`, `ProviderDbContexts.cs`, entity configurations, repositories, and seeders
- **Services (`./Services/`)**: `PartyKernelContract`, `PartyReader`, `PartyKernelPersonnelDirectoryReader` (`IPersonnelDirectorySource` fallback registered via `TryAddEnumerable` with `PersonnelSource.PartyKernel` and fail-closed `IBranchReader?` scoping), `CrmPartyReadService`, `CrmPartyWriteFacade`, `PartyBatchProvisioningEngine`, `PartyBatchDeduplicationMatcher`, `PartyCandidateSearchEngine`, `PartyFuzzySearchMatcher`, `PartyNaturalKeyBatchResolver`, `PartyContactPointUpsertHelper`, `PartyRelationshipUpsertHelper`, `PartyProvisioningPermissionPolicy`, `PartySummaryBatchHydrator`, `PartyBatchQuotaReservationHelper`
- **Providers & Jobs (`./Providers/`, `./BackgroundJobs/`)**: `PartyKernelPermissionProvider`, `PartyKernelMenuProvider`, `PartyKernelFeatureProvider`, `PartyKernelSoftDeleteCleanupJob`

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & Context**: `"partykernel"` schema via `PartyKernelDbContext` (15 entities across PG/SQL/Oracle, 15/15 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (4)**: `contact_point_create_receipts`, `party_organization_create_receipts`, `party_person_create_receipts`, `party_tenant_usages` (`Guid TenantId`).
- **`HybridStrict` (8, nullable `Guid? TenantId`)**: `contact_points`, `merge_candidates`, `parties`, `party_organizations`, `party_people`, `party_relationships`, `party_roles`, `PartyLookupSearchTerms`.
- **Shared Infrastructure (3)**: `outbox_messages` (`OutboxWriteAppend`), `inbox_messages` (`PlatformOnly`), `idempotency_receipts` (`PlatformInfraTenantScoped`).
- **Pre-Auth / Guest Lookup**: `partykernel.parties` read during guest booking views executes under explicit `IRlsElevationScope` (`PreAuthLookup`); `BackfillPartyLookupSearchTermsAsync` uses `.IgnoreQueryFilters()` and requires `IRlsElevationScope` (`BackgroundJob`/`PlatformCrossTenant`) when running across tenants.

## Invariants
- **Transactional Search Index Parity**: `PartyKernelDbContext.SaveChanges[Async]` regenerates `PartyLookupSearchTerms` (preserving `party.TenantId`) whenever tracked party/person/organization identity fields or active/deleted flags change.
- **No Permissive No-Op Cross-Module Defaults**: `PartyReader`, `PartyKernelContract`, `CrmPartyReadService`, and `CrmPartyWriteFacade` are mandatory scoped implementations backed by tenant-filtered `PartyKernelDbContext`.
- **Zero Peer `<ProjectReference>`**: `PartyKernel.Infrastructure.csproj` references only `PartyKernel.Application.csproj` and `Core.Infrastructure.csproj`.

## Side Effects
- Executes EF migrations and CRUD mutations in `"partykernel"` across SQL Server, PostgreSQL, and Oracle; rebuilds `PartyLookupSearchTerms` during saves; enqueues outbox events; runs `PartyKernelSoftDeleteCleanupJob`.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/PartyKernel.Application.Tests/PartyKernel.Application.Tests.csproj`
