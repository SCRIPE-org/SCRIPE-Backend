# OrganizationCore Module Blueprint

## System Overview
Sovereign organizational structure module (`net10.0`) owning `LegalEntity`, `BusinessUnit`, `Branch`, `Site`, `Department`, and `Team` hierarchies consumed across HRMS, Academy, Venue, CRM, and Identity through `Core.Application` contracts.

## Subdirectories & System Boundaries
- **OrganizationCore.Domain**: [./OrganizationCore.Domain/EGM.md](./OrganizationCore.Domain/EGM.md) - Structural hierarchy entities, hierarchy parent-child links, and repository interfaces.
- **OrganizationCore.Application**: [./OrganizationCore.Application/EGM.md](./OrganizationCore.Application/EGM.md) - AstraFlow CQRS handlers, cycle checks via `CompositionCycleGuard`, fail-closed operational branch scope (`OrganizationBranchScopeHelper`), lookup/existence enforcement, and Core reader implementations (`IBranchReader`, `ISiteReader`, `IDepartmentReader`).
- **OrganizationCore.Infrastructure**: [./OrganizationCore.Infrastructure/EGM.md](./OrganizationCore.Infrastructure/EGM.md) - Multi-provider `OrganizationCoreDbContext` (`"organizationcore"` schema), `BranchSearchTerm` lookup indexing, `IRlsElevationScope` ownership verifiers, `OrganizationCoreModuleSeeder`, and `OrganizationCoreDevDataSeeder`.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & DbContext**: `"organizationcore"` schema via `OrganizationCoreDbContext` (`SqlServerOrganizationCoreDbContext`, `PostgreSqlOrganizationCoreDbContext`, `OracleOrganizationCoreDbContext`, 10 mapped entities across all 3 providers, 10/10 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`HybridStrict` (7, nullable `Guid? TenantId`)**: `LegalEntity` (`legal_entities`), `BusinessUnit` (`business_units`), `Branch` (`branches`), `Site` (`sites`), `Department` (`departments`), `Team` (`teams`), `BranchSearchTerm` (`BranchSearchTerms`).
- **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).

## Global Invariants
- Zero peer `<ProjectReference>` links; exposes read models (`BranchSummary.TimeZone`, `DepartmentSummary`, batched `GetByIdsAsync`) strictly through `Core.Application` abstractions.
- Hierarchy mutations validate parent cycles fail-closed via `Core.Application/Validation/CompositionCycleGuard` and preserve tenant/operational-scope isolation.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
