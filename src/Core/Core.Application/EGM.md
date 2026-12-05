# Core.Application

## Overview
Cross-module application contracts, AstraFlow CQRS pipeline behaviors, durable idempotency primitives, contextual security abstractions, and shared DTOs for all SCRIPE modules (`net10.0`).

## Interface
- **Cross-Module Sports Kernel (`./Abstractions/Sports/`)**: `ISportsCoreContract` (`GetActiveSportsAsync`, `GetDisciplinesBySportAsync`, `IsSportValidAsync`, `IsDisciplineValidAsync`, `GetOrCreateAthleteProfileAsync`, `AddSportParticipationAsync`, `GetAthleteParticipationsAsync`, `EndSportParticipationAsync`, `GetPublicAthleteSportsAsync`, `GetCoachProfilesAsync`, `GetActiveCoachesBySportAsync`, `IsCoachQualifiedForSportAsync`, `RegisterCoachProfileAsync`), DTOs (`SportDto`, `DisciplineDto`, `AthleteProfileDto`, `AthleteSportParticipationDto`, `PublicAthleteSportDto`, `CoachSportProfileDto` with `[AstraSensitive] LicenseNumber`)
- **Platform Service Contracts (`./Abstractions/`)**: `ISequenceGenerator` (`NextAsync`, `EnsureFloorAsync`), `INotificationService` (`SendAsync` with bilingual `titleEn`/`titleAr`/`bodyEn`/`bodyAr` and `idempotencyKey`, `GetUnreadCountAsync`), `IQrCodeGenerator` (`GeneratePngDataUri`), `IOperationalScopeAccessResolver` (`CanAccessAsync`, `CanAccessBranchAsync`, `GetAccessibleBranchIdsAsync`), `IStaffReader` (`GetByIdAsync`, `GetActiveStaffIdForUserAsync`, `GetAssignedOrganizationUnitIdsForUserAsync`), `ICurrentUser`, `IIdEncryptionService`, `IFinanceContract`, `IAuditService`, `IExportService`, `ICacheService`, `IDistributedLock`, `IDateTimeProvider`
- **Pipeline Behaviors (`./Behaviors/`)**: `IdempotencyBehavior<TRequest, TResponse>`, `FieldRestrictionEnforcementBehavior<TRequest, TResponse>`, `FieldRestrictionWriteValidator<TRequest, TResponse>`, `FeatureCheckBehavior<TRequest, TResponse>`, `ValidationBehavior<TRequest, TResponse>`, `CachingBehavior<TRequest, TResponse>`, `DomainExceptionHandler<TRequest, TResponse, TException>`, `LoggingBehavior<TRequest, TResponse>`, `WebhookDispatchBehavior<TRequest, TResponse>`
- **Idempotency & Security (`./Idempotency/`, `./Security/`)**: `IIdempotentCommand`, `IIdempotentReplayResult`, `IContainsSecretsInResponse`, `ICustomIdempotencyFingerprint`, `IIdempotencyContext`, `IIdempotencyReceiptPurger`, `IModuleDbContextResolver`, `IContextualFieldRestrictionEvaluator` (`FieldRestrictionContext`), `ScripeSecureIdCodec`, `MediaUploadSecurityPolicy`
- **Result & Common (`./Common/`)**: `Result`, `Result<T>`, `Error`, `ErrorType`, `PagedResult<T>`, `PaginationBounds`, `FeatureGatePolicyRegistry`

## Invariants
- **No Peer Coupling**: Contracts in `Core.Application.Abstractions.*` expose DTOs and interfaces only; owning-module EF entities and repositories never cross module boundaries.
- **Pipeline Idempotency**: `IdempotencyBehavior` hydrates `IIdempotentCommand.IdempotencyKey` from ambient `IIdempotencyContext` prior to validation, enforces `IdempotencyConstants.MaxKeyLength` (`255`), hashes payloads (SHA-256) to reject mismatched key reuse with `409 Conflict`, and synchronizes `Idempotency-Replayed: true`.
- **Additive Field Security**: `IContextualFieldRestrictionEvaluator` implementations add context-dependent restrictions (e.g., youth safeguarding) without weakening static PBAC/FLS role grants.
- **Fail-Closed Scope Defaults**: `IOperationalScopeAccessResolver.CanAccessBranchAsync` and `GetAccessibleBranchIdsAsync` fail closed (`false` / empty) unless backed by a registered implementation.

## Side Effects
- Pipeline behaviors mutate ambient `IIdempotencyContext`, read/write `ICacheService` and `IDistributedLock`, dispatch webhooks, and invoke module `DbContext` receipt stores during command execution.

## Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
