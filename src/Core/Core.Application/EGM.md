# Core.Application

## Overview
Cross-module application contracts, AstraFlow CQRS pipeline behaviors, durable idempotency primitives, contextual security abstractions, and shared DTOs for all SCRIPE modules (`net10.0`).

## Interface
- **Cross-Module Sports Kernel (`./Abstractions/Sports/`)**: `ISportsCoreContract` (`GetActiveSportsAsync`, `GetDisciplinesBySportAsync`, `IsSportValidAsync`, `IsDisciplineValidAsync`, `GetOrCreateAthleteProfileAsync`, `AddSportParticipationAsync`, `GetAthleteParticipationsAsync`, `EndSportParticipationAsync`, `GetPublicAthleteSportsAsync`, `GetCoachProfilesAsync`, `GetActiveCoachesBySportAsync`, `IsCoachQualifiedForSportAsync`, `RegisterCoachProfileAsync`), DTOs (`SportDto`, `DisciplineDto`, `AthleteProfileDto`, `AthleteSportParticipationDto`, `PublicAthleteSportDto`, `CoachSportProfileDto` with `[AstraSensitive] LicenseNumber`)
- **Platform Service Contracts (`./Abstractions/`)**: `ISequenceGenerator` (`NextAsync`, `EnsureFloorAsync`), `INotificationService` (`SendAsync` with bilingual `titleEn`/`titleAr`/`bodyEn`/`bodyAr` and `idempotencyKey`, `GetUnreadCountAsync`), `IQrCodeGenerator` (`GeneratePngDataUri`), `IOperationalScopeAccessResolver` (`CanAccessAsync`, `CanAccessBranchAsync`, `GetAccessibleBranchIdsAsync`), `IStaffReader` (`GetByIdAsync`, `GetActiveStaffIdForUserAsync`, `GetAssignedOrganizationUnitIdsForUserAsync`), `ICurrentUser`, `IIdEncryptionService`, `IFinanceContract`, `IAuditService`, `IExportService`, `ICacheService`, `IDistributedLock`, `IDateTimeProvider`
- **Pipeline Behaviors (`./Behaviors/`)**: `IdempotencyBehavior<TRequest, TResponse>`, `FieldRestrictionEnforcementBehavior<TRequest, TResponse>`, `FieldRestrictionWriteValidator<TRequest, TResponse>`, `FeatureCheckBehavior<TRequest, TResponse>`, `ValidationBehavior<TRequest, TResponse>`, `CachingBehavior<TRequest, TResponse>`, `DomainExceptionHandler<TRequest, TResponse, TException>`, `LoggingBehavior<TRequest, TResponse>`, `WebhookDispatchBehavior<TRequest, TResponse>`
- **Idempotency & Security (`./Idempotency/`, `./Security/`)**: `IIdempotentCommand`, `IIdempotentReplayResult`, `IContainsSecretsInResponse`, `ICustomIdempotencyFingerprint`, `IIdempotencyContext`, `IIdempotencyReceiptPurger`, `IModuleDbContextResolver`, `IContextualFieldRestrictionEvaluator` (`FieldRestrictionContext`), `ScripeSecureIdCodec`, `MediaUploadSecurityPolicy`
- **Row-Level Security (`./RowLevelSecurity/`)**: `RlsSessionContextSnapshot` (`EffectiveTenantId`, `HomeTenantId`, `AllowedTenantIds`, `IsPlatformScope`, `ElevationReason`, `Empty`, `IsBypassActive`, `ComputeFingerprint()`), `IRlsContextAccessor` (`Capture()`), `IRlsElevationScope` (`CurrentReason`, `CurrentJustification`, `IsElevated`, `Begin(RlsElevationReason, string)`), `RlsHierarchyScope` (`IsActive`, `CurrentAllowedTenantIds`, `Begin(IEnumerable<Guid>)`)
- **Result, Localization & Common (`./Common/`, `./Localization/`)**: `Result`, `Result<T>`, `Error`, `ErrorType`, `ErrorCodes` (including `TenantIsolationViolation = "TENANT_ISOLATION_VIOLATION"`), `PagedResult<T>`, `PaginationBounds`, `FeatureGatePolicyRegistry`

## Invariants
- **No Peer Coupling**: Contracts in `Core.Application.Abstractions.*` expose DTOs and interfaces only; owning-module EF entities and repositories never cross module boundaries.
- **Pipeline Idempotency**: `IdempotencyBehavior` hydrates `IIdempotentCommand.IdempotencyKey` from ambient `IIdempotencyContext` prior to validation, enforces `IdempotencyConstants.MaxKeyLength` (`255`), hashes payloads (SHA-256) to reject mismatched key reuse with `409 Conflict`, and synchronizes `Idempotency-Replayed: true`.
- **Additive Field Security**: `IContextualFieldRestrictionEvaluator` implementations add context-dependent restrictions (e.g., youth safeguarding) without weakening static PBAC/FLS role grants.
- **Fail-Closed Scope Defaults**: `IOperationalScopeAccessResolver.CanAccessBranchAsync` and `GetAccessibleBranchIdsAsync` fail closed (`false` / empty) unless backed by a registered implementation.
- **Fail-Closed RLS Context & Audited Elevation**: `RlsSessionContextSnapshot.Empty` defaults to no tenant, `IsPlatformScope = false`, and `RlsElevationReason.None`; `ComputeFingerprint()` yields a deterministic canonical string for O(1) transaction/connection change detection. `IRlsElevationScope.Begin(...)` requires an explicit non-`None` `RlsElevationReason` and non-empty justification, restoring prior async-local frames on disposal. `RlsHierarchyScope` normalizes and deduplicates verified descendant tenant IDs strictly for read-only hierarchical queries (never bypassing write guards).

## Side Effects
- Pipeline behaviors mutate ambient `IIdempotencyContext`, read/write `ICacheService` and `IDistributedLock`, dispatch webhooks, and invoke module `DbContext` receipt stores during command execution.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
