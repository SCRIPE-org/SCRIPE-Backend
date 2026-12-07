# OrganizationCore.Infrastructure Blueprint

## System Overview
Multi-provider EF Core persistence, search term indexing, configurations, and idempotent seeders for `OrganizationCore`.

## Infrastructure Boundaries
- `OrganizationCoreDbContext` + `ProviderDbContexts` (`SqlServer`, `PostgreSql`, `Oracle`) + `OrganizationCoreUnitOfWork`.
- `BranchSearchCandidateTerms` & `BranchSearchTermConfiguration` for multilingual EN/AR search normalization.
- `OrganizationCoreModuleSeeder` and `OrganizationCoreDevDataSeeder` for deterministic tenant organizational graphs.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & Context**: `"organizationcore"` schema via `OrganizationCoreDbContext` (10 entities across PG/SQL/Oracle, 10/10 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`HybridStrict` (7, nullable `Guid? TenantId`)**: `legal_entities`, `business_units`, `branches`, `sites`, `departments`, `teams`, `BranchSearchTerms`.
- **Shared Infrastructure (3)**: `outbox_messages` (`OutboxWriteAppend`), `inbox_messages` (`PlatformOnly`), `idempotency_receipts` (`PlatformInfraTenantScoped`).
