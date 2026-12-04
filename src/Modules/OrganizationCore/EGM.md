# OrganizationCore Module Blueprint

## System Overview
Sovereign organizational structure module (`net10.0`) owning `LegalEntity`, `BusinessUnit`, `Branch`, `Site`, `Department`, and `Team` hierarchies consumed across HRMS, Academy, Venue, CRM, and Identity through `Core.Application` contracts.

## Subdirectories & System Boundaries
- **OrganizationCore.Domain**: [./OrganizationCore.Domain/EGM.md](./OrganizationCore.Domain/EGM.md) - Structural hierarchy entities, hierarchy parent-child links, and repository interfaces.
- **OrganizationCore.Application**: [./OrganizationCore.Application/EGM.md](./OrganizationCore.Application/EGM.md) - AstraFlow CQRS handlers, cycle checks via `CompositionCycleGuard`, `SetDepartmentStatusCommandHandler`, and Core reader implementations (`IBranchReader`, `IDepartmentReader` with batched `GetByIdsAsync`).
- **OrganizationCore.Infrastructure**: [./OrganizationCore.Infrastructure/EGM.md](./OrganizationCore.Infrastructure/EGM.md) - Multi-provider `OrganizationCoreDbContext` (`"organization_core"` schema), `BranchSearchTerm` lookup indexing, `OrganizationCoreModuleSeeder`, and `OrganizationCoreDevDataSeeder`.

## Global Invariants
- Zero peer `<ProjectReference>` links; exposes read models (`BranchSummary.TimeZone`, `DepartmentSummary`, batched `GetByIdsAsync`) strictly through `Core.Application` abstractions.
- Hierarchy mutations validate parent cycles fail-closed via `Core.Application/Validation/CompositionCycleGuard` and preserve tenant/operational-scope isolation.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
