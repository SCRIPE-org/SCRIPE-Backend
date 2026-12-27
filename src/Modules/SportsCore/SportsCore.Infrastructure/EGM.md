# SportsCore.Infrastructure

## Overview
Multi-provider EF Core persistence (`sportscore` schema), `ISportsCoreContract` sovereign implementation, seeders, and feature/permission providers for the SportsCore Shared Kernel.

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddSportsCoreModule(IServiceCollection, IConfiguration)` — registers `AddSportsCoreApplication`, multi-provider `SportsCoreDbContext` (`SqlServerSportsCoreDbContext`, `OracleSportsCoreDbContext`, `PostgreSqlSportsCoreDbContext`), `AddOutboxProcessing<SportsCoreDbContext>()`, `ISportsCoreContract` -> `SportsCoreContract`, `SportsCoreModuleRegistration` (`/api/v1/sports`), `SportsCoreModuleSeeder`, `SportsCoreFeatureProvider`, `SportsCorePermissionProvider`
- **Cross-Module Contract (`./Services/SportsCoreContract.cs`)**: Implements `ISportsCoreContract` over `SportsCoreDbContext` (`GetActiveSportsAsync`, `GetDisciplinesBySportAsync`, `GetSportByIdAsync`, `GetDisciplineByIdAsync`, `IsSportValidAsync`, `IsDisciplineValidAsync`, `GetOrCreateAthleteProfileAsync`, `AddSportParticipationAsync`, `GetAthleteParticipationsAsync`, `EndSportParticipationAsync`, `GetPublicAthleteSportsAsync`, `GetCoachProfilesAsync`, `GetActiveCoachesBySportAsync`, `IsCoachQualifiedForSportAsync`, `RegisterCoachProfileAsync`)
- **Persistence & Seeding (`./Persistence/`)**: `SportsCoreDbContext` (schema `"sportscore"`, `IncludeOutboxInMigrations = true`, unique `(TenantId, ContactId)` on `AthleteProfiles`, `(SportId, Code)` on `Disciplines`), `SportsCoreModuleSeeder`, `SportsCoreDevDataSeeder`
- **Providers (`./Providers/`)**: `SportsCoreFeatureProvider` (`SportsCore.Enabled` default `"true"`), `SportsCorePermissionProvider` (`sports-core.sports.view`, `sports-core.sports.manage`)

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & Context**: `"sportscore"` schema via `SportsCoreDbContext` (8 entities across PG/SQL/Oracle, 8/8 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`HybridStrict` (3, nullable `Guid? TenantId`)**: `AthleteProfiles`, `AthleteSportParticipations`, `CoachSportProfiles`.
- **`PlatformGlobalWriteFenced` (2)**: `Sports`, `Disciplines` — globally readable (`SELECT`), writes fenced to platform scope or explicit elevation.
- **Shared Infrastructure (3)**: `outbox_messages` (`OutboxWriteAppend`), `inbox_messages` (`PlatformOnly`), `idempotency_receipts` (`PlatformInfraTenantScoped`).

## Invariants
- **Tenant Context Authority**: `SportsCoreContract.TryAuthorizeTenantContext` enforces `_currentUser?.IsAuthenticated == true && _currentUser.TenantId == tenantId` (or explicit `SeedingScope.IsActive`), rejecting spoofed tenant IDs with `Error.Unauthorized("SportsCore.UnauthorizedTenant", ...)`.
- **Non-PII Public Athlete Sports**: `GetPublicAthleteSportsAsync` verifies active non-deleted `AthleteProfile` in `tenantId`, checks `!IsDeleted && IsActive` on both `Sport` and `Discipline`, and returns strictly `PublicAthleteSportDto` display names with zero PII.
- **License Expiry & Soft-Delete Filtering**: `GetActiveCoachesBySportAsync` and `IsCoachQualifiedForSportAsync` filter `!IsDeleted && IsActive` and `LicenseExpiryDate == null || LicenseExpiryDate >= today`.
- **Idempotent Participation Upsert**: `AddSportParticipationAsync` upserts by `(TenantId, AthleteProfileId, SportId)` and reactivates inactive records rather than creating duplicates.

## Side Effects
- Reads/writes `"sportscore"` schema tables (`Sports`, `Disciplines`, `AthleteProfiles`, `AthleteSportParticipations`, `CoachSportProfiles`) and outbox tables across SQL Server, PostgreSQL, and Oracle.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
