# SportsCore Blueprint

## System Overview
Sovereign Shared Kernel module (`net10.0`) owning canonical sports and disciplines taxonomy, tenant-scoped athlete sporting profiles, sport participations, and coach sport qualification profiles exposed via `ISportsCoreContract`.

## Subdirectories & System Boundaries
- **SportsCore.Domain**: [./SportsCore.Domain/EGM.md](./SportsCore.Domain/EGM.md) - `Sport`, `Discipline`, `AthleteProfile`, `AthleteSportParticipation`, and `CoachSportProfile` entities.
- **SportsCore.Application**: [./SportsCore.Application/EGM.md](./SportsCore.Application/EGM.md) - Feature-gated CQRS taxonomy queries (`GetSportsQuery`, `GetDisciplinesBySportQuery`, `GetSportByIdQuery`) and entity catalog/existence services.
- **SportsCore.Infrastructure**: [./SportsCore.Infrastructure/EGM.md](./SportsCore.Infrastructure/EGM.md) - Multi-provider `SportsCoreDbContext` (`"sportscore"` schema), `SportsCoreContract` (`ISportsCoreContract`), seeders, `SportsCoreFeatureProvider`, and `SportsCorePermissionProvider`.

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & DbContext**: `"sportscore"` schema via `SportsCoreDbContext` (`SqlServerSportsCoreDbContext`, `OracleSportsCoreDbContext`, `PostgreSqlSportsCoreDbContext`, 8 mapped entities across all 3 providers, 8/8 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`HybridStrict` (3, nullable `Guid? TenantId`)**: `AthleteProfile` (`AthleteProfiles`), `AthleteSportParticipation` (`AthleteSportParticipations`), `CoachSportProfile` (`CoachSportProfiles`).
- **`PlatformGlobalWriteFenced` (2)**: `Sport` (`Sports`), `Discipline` (`Disciplines`) — globally readable (`SELECT`), writes fenced to platform scope or explicit elevation.
- **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).

## Global Invariants
- **Decoupled Shared Kernel**: `SportsCore.Enabled` defaults to `"true"` independently of `Academy.Enabled`; peer modules consume `ISportsCoreContract` from `Core.Application` with zero `<ProjectReference>` to `SportsCore.*`.
- **Tenant & Anonymous Projection Safety**: `SportsCoreContract` enforces authenticated `_currentUser.TenantId` (or `SeedingScope.IsActive`) for all tenant-owned mutations/reads and exposes `GetPublicAthleteSportsAsync` strictly as a non-PII projection (`PublicAthleteSportDto`).
- **Multi-Provider Schema Parity**: `SportsCoreDbContext` maintains synchronized migrations across SQL Server, PostgreSQL, and Oracle with outbox support (`IncludeOutboxInMigrations = true`).

## Global Side Effects
- Owns `"sportscore"` schema tables (`Sports`, `Disciplines`, `AthleteProfiles`, `AthleteSportParticipations`, `CoachSportProfiles`) and transactional outbox records; registers `/api/v1/sports` module metadata.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
