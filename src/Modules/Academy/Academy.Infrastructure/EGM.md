# Academy.Infrastructure

## Overview
Multi-provider EF Core persistence (`academy` schema), 3-TX idempotency receipt integration, bounded keyset DataExchange providers, DataTransfer reporting providers, PBAC permission/menu providers, background jobs, and Core-backed infrastructure services for Academy.

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddAcademyModule(IServiceCollection, IConfiguration)` — registers `AddAcademyApplication`, multi-provider `AcademyDbContext` (`SqlServerAcademyDbContext`, `OracleAcademyDbContext`, `PostgreSqlAcademyDbContext`), `AddOutboxProcessing<AcademyDbContext>()`, `AddModuleReceiptContext<AcademyDbContext>("Academy")`, `IAcademyUnitOfWork`, `IAcademyRepository<>`, `IAcademyAssignmentScopeGuard` -> `AcademyAssignmentScopeGuard`, `ITrainingSessionStore`, `ISessionAttendanceStore`, `IAthleteNumberGenerator` -> `AthleteNumberGenerator`, `ISessionLifecycleNotificationService` -> `SessionLifecycleNotificationService`, `IAutoRegisteredJob` workers (`AcademySoftDeleteCleanupJob`, `SessionStartReminderJob`), `AcademyModuleRegistration` (`/api/v1/academy`), `AcademyModuleSeeder`, `AcademyPermissionProvider`, `AcademyMenuProvider`, 5 `IEntityDataExchangeProvider` implementations, and 2 `IReportDatasetProvider` implementations (`academy.operational`, `academy.fees-receivable`)
- **Persistence (`./Persistence/`)**: `AcademyDbContext` (schema `"academy"`, `IncludeOutboxInMigrations = true`, `CK_Trials_OverallScore_Range` check constraint `[0, 10]`, `ApplyTenantFilters`), `AcademyRepository<T>`, `AcademyUnitOfWork`, `TrainingSessionStore`, `SessionAttendanceStore`, entity configurations under `./Persistence/Configurations/`
- **DataExchange & Reporting (`./DataExchange/`, `./Reporting/`)**: `AcademyAthleteDataExchangeProvider`, `AcademyGroupDataExchangeProvider`, `AcademyGroupMembershipDataExchangeProvider`, `AcademySessionAttendanceDataExchangeProvider`, `AcademyFeesReceivableDataExchangeProvider` (bounded 500-row keyset `AsNoTracking()` batching); `AcademyOperationalReportDatasetProvider`, `AcademyFeesReceivableReportDatasetProvider` (also implementing `IAcademyOperationalReportDatasetBuilder` / `IAcademyFeesReceivableReportDatasetBuilder`)
- **Security & Services (`./Security/`, `./Services/`)**: `AcademyAssignmentScopeGuard` (evaluates `PermissionScopes` including omitted scope keys and queries `IPersonnelDirectoryReader` + `GroupCoaches`/`SessionCoaches`), `AthleteNumberGenerator` (delegates `"academy-athlete"` / `"ATH-{00000}"` with `SequenceResetPeriod.None` to Core `ISequenceGenerator`), `SessionLifecycleNotificationService`
- **Providers (`./Providers/`)**: `AcademyPermissionProvider`, `AcademyMenuProvider` (`WorkspaceDefinition` key `"academy"`, `FeatureFlag = "Academy.Enabled"`)

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & Context**: `"academy"` schema via `AcademyDbContext` (20 entities across PG/SQL/Oracle, 20/20 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (6)**: `AthleteNumberSequences`, `AttendanceCorrections`, `SessionAttendance`, `TrainingSessions`, `TrainingSessionCoaches`, `TrainingSessionSchedulingFences`.
- **`HybridStrict` (11)**: `Athletes`, `Enrollments`, `Programs`, `Seasons`, `TenantSports`, `Trials`, `ExternalLocations`, `GroupMemberships`, `Offerings`, `TrainingGroups`, `GroupCoaches`.
- **Shared Infrastructure (3)**: `outbox_messages` (`OutboxWriteAppend`), `inbox_messages` (`PlatformOnly`), `idempotency_receipts` (`PlatformInfraTenantScoped`).

## Invariants
- **Assignment Guard Fail-Closed**: `AcademyAssignmentScopeGuard.IsAssignmentRestricted` returns `true` (restricted) whenever user ID is absent, permission is missing, `PermissionScopes[permission]` is `"own"`, or the expansion permission (`academy-sessions.view-all`) is missing or `"own"`.
- **Single Sequence & Receipt Authorities**: `AthleteNumberGenerator` delegates sequence allocation to Core `ISequenceGenerator`; idempotency receipts share `AddModuleReceiptContext<AcademyDbContext>("Academy")` purged by Core's `RegisteredModuleReceiptPurger`.
- **Check Constraint & Multi-DB Parity**: `AcademyDbContext.ApplyTrialScoreInvariant` quotes column identifiers dynamically per provider (`[col]` on SQL Server, `"col"` on PostgreSQL/Oracle), keeping all three provider models in sync.
- **Zero Peer `<ProjectReference>`**: `Academy.Infrastructure.csproj` references only `Academy.Application` and `Core.Infrastructure`.

## Side Effects
- Executes EF migrations and CRUD mutations in schema `"academy"` across SQL Server, PostgreSQL, and Oracle; enqueues outbox events and Hangfire/Quartz background jobs (`AcademySoftDeleteCleanupJob`, `SessionStartReminderJob`).

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
