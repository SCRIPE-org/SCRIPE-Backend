# OrganizationCore.Infrastructure Blueprint

## System Overview
Multi-provider EF Core persistence, search term indexing, configurations, and idempotent seeders for `OrganizationCore`.

## Infrastructure Boundaries
- `OrganizationCoreDbContext` + `ProviderDbContexts` (`SqlServer`, `PostgreSql`, `Oracle`) + `OrganizationCoreUnitOfWork`.
- `BranchSearchCandidateTerms` & `BranchSearchTermConfiguration` for multilingual EN/AR search normalization.
- `OrganizationCoreModuleSeeder` and `OrganizationCoreDevDataSeeder` for deterministic tenant organizational graphs.
