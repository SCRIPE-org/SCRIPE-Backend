# Core Blueprint

## System Overview
Shared platform kernel for `SCRIPE-Backend` (`net10.0`), providing clean-architecture domain primitives, multi-database Row-Level Security (RLS) contracts and Supavisor-safe enforcement interceptors, cross-module contracts (`ISportsCoreContract`, `IFinanceContract`, `IStaffReader`, `IOperationalScopeAccessResolver`, `ISequenceGenerator`, `INotificationService`, `IQrCodeGenerator`), AstraFlow CQRS behaviors, multi-DB EF Core abstractions, and shared infrastructure services.

## Subdirectories & System Boundaries
- **Core.Domain**: [./Core.Domain/EGM.md](./Core.Domain/EGM.md) - Zero-dependency domain primitives (`AuditableEntity<TId>`, `AgePolicy`, `AuditRedactedAttribute`), RLS classification/elevation/mode enums (`RlsTableTier` with all 10 tiers including `PlatformOnly`, `PlatformGlobalWriteFenced`, `OutboxWriteAppend`; `RlsElevationReason` including `AuditWrite`, `IdentityResolution`; `RlsEnforcementMode`), `TenantIsolationViolationException`, shared entities (`CoreSequenceCounter`, `ModuleIdempotencyReceipt`, `NotificationDispatchRecord`), specifications, and events.
- **Core.Application**: [./Core.Application/EGM.md](./Core.Application/EGM.md) - Cross-module contracts (`ISportsCoreContract`, `ISequenceGenerator`, `INotificationService`, `IQrCodeGenerator`, `IOperationalScopeAccessResolver`, `IContextualFieldRestrictionEvaluator`), RLS session/elevation abstractions (`RlsSessionContextSnapshot`, `IRlsContextAccessor`, `IRlsElevationScope`, `RlsHierarchyScope`), `ErrorCodes.TenantIsolationViolation`, `Result<T>`, and pipeline behaviors (`IdempotencyBehavior`, `FieldRestrictionEnforcementBehavior`, `FeatureCheckBehavior`).
- **Core.Infrastructure**: [./Core.Infrastructure/EGM.md](./Core.Infrastructure/EGM.md) - Multi-provider `CoreDbContext` (`"core"` schema), dual-connection `DatabaseOptions` (`ConnectionString` + `MigrationConnectionString`), Multi-DB RLS runtime (`RowLevelSecurityOptions`, `RlsPolicyRegistry` covering 377/377 EF entities, `RlsDbContextRegistry`, `RlsProviderSqlAdapter`, `RlsDbConnectionInterceptor`, `RlsDbTransactionInterceptor`, `RlsDbCommandInterceptor`, `TenantWriteGuardInterceptor`, `RlsRuntimeRoleVerifier`, and `Provisioning/` DDL generators & `RlsVerificationProbe`), `SequenceGenerator`, `NotificationService`, `QrCodeGenerator`, `IdEncryptionService`, `RegisteredModuleReceiptPurger`, and outbox/storage/export services.

## Global Invariants
- **Strict Clean Layering**: `Core.Domain` -> zero peer/framework dependencies; `Core.Application` -> `Core.Domain`; `Core.Infrastructure` -> `Core.Application`.
- **Platform Single Sources of Truth**: Sequences (`ISequenceGenerator`), QR PNG generation (`IQrCodeGenerator`), AES-GCM wire IDs (`IIdEncryptionService`), receipt purging (`RegisteredModuleReceiptPurger`), Multi-DB RLS session stamping (`RlsProviderSqlAdapter`), and age math (`AgePolicy`) live in Core so modules never duplicate them.
- **Fail-Closed Cross-Module Boundaries**: Branch operational scope (`IOperationalScopeAccessResolver.CanAccessBranchAsync` / `GetAccessibleBranchIdsAsync`) and staff lookup (`IStaffReader`) fail closed when unauthenticated, unscoped, or unimplemented.
- **Fail-Closed Multi-DB Row-Level Security**: `Database:RowLevelSecurity` defaults to `Enabled = true`, `EnforcementMode = Enforce`, and `VerifyRuntimeRoleOnStartup = true` across all environments. `RlsPolicyRegistry` classifies all 377 EF-mapped entities across all 22 DbContexts with 377/377 RLS-protected (0 unprotected `PlatformGlobal`). All EF Core contexts use scoped `AddDbContext` (never `AddDbContextPool`), PostgreSQL stamps strictly transaction-local `pg_catalog.set_config(..., true)` for Supavisor `:6543` safety, `TenantWriteGuardInterceptor` blocks cross-tenant writes and re-parenting, and `RlsRuntimeRoleVerifier` rejects RLS-bypassing runtime roles across all registered runtime connections (`rolsuper OR rolbypassrls` on PostgreSQL, `sysadmin`/`db_owner`/`ALTER ANY SECURITY POLICY` on SQL Server, `EXEMPT ACCESS POLICY` on Oracle).

## Global Side Effects
- Manages `"core"` schema tables (`CoreSequenceCounters`) across SQL Server, PostgreSQL, and Oracle, stamps provider-specific RLS session context (`app.*` GUCs, `SESSION_CONTEXT`, `SCRIPE_RLS_PKG`) on relational connections/transactions, verifies runtime DB role posture at startup, dispatches SignalR/email notifications, uses Redis cache/locks, and prunes expired idempotency receipts across registered module `DbContext`s.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe db rls status` and `scripe db rls verify`
