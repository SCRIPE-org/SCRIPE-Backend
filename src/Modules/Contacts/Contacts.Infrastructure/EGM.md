# Contacts.Infrastructure

> **Scope:** `SCRIPE-Backend/src/Modules/Contacts/Contacts.Infrastructure/` · **Classification:** `Peanut (Component)`

## Overview
Multi-provider EF Core persistence (`contacts` schema with live search-term synchronization), cross-module Contacts/CRM directory contracts, batch deduplication and provisioning engines, Data Exchange providers, seeders, and cleanup jobs (`net10.0`).

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddContactsModule(IServiceCollection, IConfiguration)` — registers `AddContactsApplication`, multi-provider `ContactsDbContext` (`SqlServerContactsDbContext`, `OracleContactsDbContext`, `PostgreSqlContactsDbContext`), `AddOutboxProcessing<ContactsDbContext>()`, `AddModuleReceiptContext<ContactsDbContext>("Contacts")`, `IContactsUnitOfWork` (`ContactsUnitOfWork`), 10 repositories, reader/store implementations (`PartyTenantUsageStore`, `PartyIdentityAuditReader`, `PartyContactLookupReader`, `PartyEntityLookupReader`), cross-module contracts (`IContactReader` -> `ContactReader`, `IContactsContract` -> `ContactsContract`, `ICrmContactDirectoryReadService` -> `CrmContactDirectoryReadService`, `ICrmContactDirectoryWriteFacade` -> `CrmContactDirectoryWriteFacade`, `ContactsPersonnelDirectoryReader` via `TryAddEnumerable` with `PersonnelSource.Contacts = 1`), 3 `IEntityDataExchangeProvider` implementations (`PersonProfileDataExchangeProvider`, `OrganizationProfileDataExchangeProvider`, `ContactPointDataExchangeProvider`), `ContactsSoftDeleteCleanupJob`, `ContactsModuleRegistration` (`/api/v1/contacts`), `ContactsModuleSeeder`, `ContactsDevDataSeeder`, `ContactsPermissionProvider`, `ContactsMenuProvider`, and `ContactsFeatureProvider`.
- **Persistence (`./Persistence/`)**: `ContactsDbContext` (`ModuleName = "Contacts"`, schema `"contacts"`, `IncludeOutboxInMigrations = true`, `ApplyConfigurations`, `ApplyTenantFilters`, `SynchronizePartyLookupSearchTermsAsync`, `BackfillPartyLookupSearchTermsAsync`), `ContactLookupSearchTerm` & `ContactLookupSearchCandidateTerms`, provider subclasses, entity configurations, repositories, and seeders.
- **Services (`./Services/`)**: `ContactsContract`, `ContactReader`, `ContactsPersonnelDirectoryReader`, `ContactsPersonnelLookupHelper`, `CrmContactDirectoryReadService`, `CrmContactDirectoryWriteFacade`, `ContactBatchProvisioningEngine`, `ContactBatchDeduplicationMatcher`, `ContactBatchQuotaReservationHelper`, `ContactBatchUpdateHelper`, `ContactCandidateSearchEngine`, `ContactFuzzySearchMatcher`, `ContactNaturalKeyBatchResolver`, `ContactPointSearchHelper`, `ContactPointUpsertHelper`, `ContactRelationshipUpsertHelper`, `ContactProvisioningPermissionPolicy`, `ContactSummaryBatchHydrator`.
- **Providers & Jobs (`./Providers/`, `./BackgroundJobs/`)**: `ContactsPermissionProvider` (37 permissions across 7 hyphenated resources), `ContactsMenuProvider` (workspace `"contacts"`, `/contacts`, `contacts-directory`), `ContactsFeatureProvider` (4 features/quotas), `ContactsSoftDeleteCleanupJob`.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & Context**: `"contacts"` schema (`CONTACTS` on Oracle) via `ContactsDbContext` (15 entities across PG/SQL/Oracle, 15/15 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (4)**: `contact_point_create_receipts`, `organization_profile_create_receipts`, `person_profile_create_receipts`, `contact_tenant_usages` (`Guid TenantId`, `CK_contact_tenant_usages_used_nonnegative`).
- **`HybridStrict` (8, nullable `Guid? TenantId`)**: `contact_points`, `merge_candidates`, `contacts`, `organization_profiles`, `person_profiles`, `contact_relationships`, `contact_roles`, `contact_lookup_search_terms` (lowercased snake_case on PG/Oracle; no mixed-case `.ToTable("PartyLookupSearchTerms")` override).
- **Shared Infrastructure (3)**: `outbox_messages` (`OutboxWriteAppend`), `inbox_messages` (`PlatformOnly`), `idempotency_receipts` (`PlatformInfraTenantScoped`).
- **Pre-Auth / Guest Lookup**: `contacts.contacts` read during guest booking views executes under explicit `IRlsElevationScope` (`PreAuthLookup`); `BackfillPartyLookupSearchTermsAsync` uses `.IgnoreQueryFilters()` and requires `IRlsElevationScope` (`BackgroundJob`/`PlatformCrossTenant`) when running across tenants.

## Invariants
- **Transactional Search Index Parity**: `ContactsDbContext.SaveChanges[Async]` regenerates `contact_lookup_search_terms` (preserving `party.TenantId`) whenever tracked contact/person/organization identity fields or active/deleted flags change.
- **3-Provider Lineage & Oracle Baseline (`ADR-P03-02`)**: PostgreSQL and SQL Server preserve historical `#1–#5` plus `#6 RenamePartyKernelToContacts`; Oracle ships clean-install `#1 InitialContacts` targeting `CONTACTS` alongside the `OR-A2` `expdp`/`impdp REMAP_SCHEMA` runbook (`docs/runbooks/p03-oracle-remap-partykernel-to-contacts.md`).
- **Zero Peer `<ProjectReference>`**: `Contacts.Infrastructure.csproj` references only `Contacts.Application.csproj` and `Core.Infrastructure.csproj`.

## Side Effects
- Executes EF migrations and CRUD mutations in `"contacts"` across SQL Server, PostgreSQL, and Oracle; rebuilds `contact_lookup_search_terms` during saves; enqueues outbox events; runs `ContactsSoftDeleteCleanupJob`.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Contacts.Application.Tests/Contacts.Application.Tests.csproj -c Release`
