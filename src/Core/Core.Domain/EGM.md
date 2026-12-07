# Core.Domain

## Overview
Zero-dependency domain primitives, multi-tenant/concurrency/audit contracts, shared domain entities, specifications, reference data, and provider-agnostic domain policies shared across all SCRIPE modules (`net10.0`).

## Interface
- **Primitives (`./Primitives/`)**: `Entity<TId>`, `AggregateRoot<TId>`, `AuditableEntity<TId>`, `IAuditable`, `IEntity`, `ISoftDeletable`, `TimeInterval`, `ValueObject`
- **Abstractions & Attributes (`./Abstractions/`)**: `IRepository<T>`, `IReadRepository<T>`, `IWriteRepository<T>`, `IUnitOfWork`, `ISpecification<T>`, `Specification<T>`, `ITenantAwareEntity`, `IConcurrencyAwareEntity`, `IOwnerScopedEntity`, `IDepartmentScopedEntity` (`./Abstractions/IDataScopedEntities.cs`), `AuditRedactedAttribute`, `GdprRetentionAttribute`
- **Shared Entities (`./Entities/`)**: `CoreSequenceCounter`, `ModuleIdempotencyReceipt`, `NotificationDispatchRecord`, `NotificationPreference`, `UserNotification`, `AuditLog`, `MessageTemplate`, `SentEmailLog`, `WebhookSubscription`, `WebhookDeliveryLog`
- **Enums (`./Enums/`)**: `SequenceResetPeriod`, `NotificationType`, `NotificationTarget`, `NotificationCategory`, `NotificationDispatchStatus`, `Currency`, `EmailSenderRole`, `PaymentGatewayType`, `RefundType`
- **Events (`./Events/`)**: `IDomainEvent` (extends `INotification`), `EntityChangeAuditCommittedEvent`, `EntityDeletedEvent`, `TenantPermissionsChangedEvent`, `TenantSettingsChangedEvent`
- **Row-Level Security (`./RowLevelSecurity/`)**: `RlsTableTier` (`StrictTenant`, `HybridStrict`, `HybridGlobalInheritedRead`, `ChildParentScoped`, `PlatformInfraTenantScoped`, `PlatformGlobal`, `CrossTenantIdentity`, `PlatformOnly`, `PlatformGlobalWriteFenced`, `OutboxWriteAppend`), `RlsElevationReason` (`None`, `SystemSeeder`, `PreAuthLookup`, `WebhookIngress`, `BackgroundJob`, `PlatformCrossTenant`, `HierarchyRead`, `SovereignSelfAccount`, `DataExchange`, `ComplianceDsr`, `HealthCheck`, `TestFixture`, `AuditWrite`, `IdentityResolution`), `RlsEnforcementMode` (`Off`, `Audit`, `Enforce`)
- **Exceptions (`./Exceptions/`)**: `TenantIsolationViolationException` (extends `UnauthorizedAccessException`, carries `EntityName`, `Operation`, `ActorTenantId`, `EntityTenantId`, `OriginalEntityTenantId`)
- **Utilities & Reference Data (`./Utilities/`, `./ReferenceData/`)**: `AgePolicy` (`ExactAge`, `IsMinor`), `Bcp47`, `Iso3166`, `Iso4217`, `InternalTenantConstants`

## Invariants
- **Strict Dependency Isolation**: `Core.Domain.csproj` references only `AstraFlow.Contracts` and `Ardalis.Specification`; it never depends on EF Core, ASP.NET Core, or peer modules.
- **Provider-Agnostic Age Policy**: `AgePolicy.ExactAge(DateOnly?, DateOnly)` returns `null` when DOB is absent or `DateOnly.MinValue`; `AgePolicy.IsMinor(..., adultAge = 18)` enforces positive `adultAge` via `ArgumentOutOfRangeException.ThrowIfNegativeOrZero`.
- **Audit Redaction Contract**: Properties marked `[AuditRedacted]` (`AuditRedactedAttribute`) are omitted from entity-change audit payloads while remaining available to authorized reads/writes.
- **Composite Counter Scoping**: `CoreSequenceCounter` scopes durable sequences by `(TenantId, SequenceKey, PeriodKey)` with `PeriodKey` defaulting to `"ALL"` or UTC year `"yyyy"`.
- **Tenant Isolation Exception Mapping**: `TenantIsolationViolationException` derives from `UnauthorizedAccessException` so AstraFlow's `DomainExceptionHandler` automatically maps write-side tenant isolation violations to `ErrorType.Forbidden` (HTTP `403 Forbidden`) without leaking cross-tenant data.

## Side Effects
- Pure domain library with no direct I/O, network calls, or database mutations; domain events and entities are persisted by Infrastructure contexts (`CoreDbContext`, `IdentityDbContext`, and module `BaseDbContext` derivatives).

## Verification
- Run: `scripe build backend`
- Run: `dotnet test SCRIPE-Backend/tests/Core.Domain.Tests/Core.Domain.Tests.csproj`
