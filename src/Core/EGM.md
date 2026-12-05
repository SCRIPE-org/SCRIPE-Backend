# Core Blueprint

## System Overview
Shared platform kernel for `SCRIPE-Backend` (`net10.0`), providing clean-architecture domain primitives, cross-module contracts (`ISportsCoreContract`, `IFinanceContract`, `IStaffReader`, `IOperationalScopeAccessResolver`, `ISequenceGenerator`, `INotificationService`, `IQrCodeGenerator`), AstraFlow CQRS behaviors, multi-DB EF Core abstractions, and shared infrastructure services.

## Subdirectories & System Boundaries
- **Core.Domain**: [./Core.Domain/EGM.md](./Core.Domain/EGM.md) - Zero-dependency domain primitives (`AuditableEntity<TId>`, `AgePolicy`, `AuditRedactedAttribute`), shared entities (`CoreSequenceCounter`, `ModuleIdempotencyReceipt`, `NotificationDispatchRecord`), specifications, and events.
- **Core.Application**: [./Core.Application/EGM.md](./Core.Application/EGM.md) - Cross-module contracts (`ISportsCoreContract`, `ISequenceGenerator`, `INotificationService`, `IQrCodeGenerator`, `IOperationalScopeAccessResolver`, `IContextualFieldRestrictionEvaluator`), `Result<T>`, and pipeline behaviors (`IdempotencyBehavior`, `FieldRestrictionEnforcementBehavior`, `FeatureCheckBehavior`).
- **Core.Infrastructure**: [./Core.Infrastructure/EGM.md](./Core.Infrastructure/EGM.md) - Multi-provider `CoreDbContext` (`"core"` schema), `SequenceGenerator`, `NotificationService`, `QrCodeGenerator`, `IdEncryptionService`, `RegisteredModuleReceiptPurger`, and outbox/storage/export services.

## Global Invariants
- **Strict Clean Layering**: `Core.Domain` -> zero peer/framework dependencies; `Core.Application` -> `Core.Domain`; `Core.Infrastructure` -> `Core.Application`.
- **Platform Single Sources of Truth**: Sequences (`ISequenceGenerator`), QR PNG generation (`IQrCodeGenerator`), AES-GCM wire IDs (`IIdEncryptionService`), receipt purging (`RegisteredModuleReceiptPurger`), and age math (`AgePolicy`) live in Core so modules never duplicate them.
- **Fail-Closed Cross-Module Boundaries**: Branch operational scope (`IOperationalScopeAccessResolver.CanAccessBranchAsync` / `GetAccessibleBranchIdsAsync`) and staff lookup (`IStaffReader`) fail closed when unauthenticated, unscoped, or unimplemented.

## Global Side Effects
- Manages `"core"` schema tables (`CoreSequenceCounters`) across SQL Server, PostgreSQL, and Oracle, SignalR/email notification dispatch, Redis cache/locks, and expired idempotency receipt pruning across registered module `DbContext`s.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
