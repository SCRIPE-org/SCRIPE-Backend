# Core.Infrastructure

## Overview
Platform infrastructure implementations for multi-provider EF Core persistence (`SqlServer`, `Oracle`, `PostgreSQL`), durable atomic sequences, AES-GCM ID encryption, QR generation, SignalR/email notifications, outbox processing, and shared module receipt purging.

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddCoreInfrastructure(IServiceCollection, IConfiguration, IHostEnvironment?)`
- **Persistence & Multi-DB (`./Persistence/`, `./Database/`, `./Outbox/`)**: `CoreDbContext` (schema `"core"`, `DbSet<CoreSequenceCounter>`), `SqlServerCoreDbContext`, `OracleCoreDbContext`, `PostgreSqlCoreDbContext`, `CoreModuleSeeder` (`Order = -100`), `CoreSequenceCounterConfiguration`, `BaseDbContext`, `OutboxTableInitializer`, `AuditableEntityInterceptor`
- **Idempotency (`./Idempotency/`)**: `RegisteredModuleReceiptPurger` (`IIdempotencyReceiptPurger` scanning `ModuleReceiptContextRegistry`), `ModuleReceiptContextRegistry` (`AddModuleReceiptContext<TDbContext>()`), `ModuleDbContextResolver`, `IdempotencyStartupValidator`
- **Shared Services (`./Services/`)**: `SequenceGenerator` (`ISequenceGenerator`), `NotificationService` (`INotificationService` + `NotificationService.EmailDispatch.cs`), `QrCodeGenerator` (`IQrCodeGenerator` using `QRCoder`), `IdEncryptionService` (`IIdEncryptionService` AES-GCM `[Nonce 12B][Tag 16B][Ciphertext]`), `CurrentUserService`, `AuditService`, `DataScopeService`, `DownloadService`, `FileService`, `UploadService`, `WebhookService`, `AuditExportService`
- **Security (`./Security/`)**: `AuthCookiePolicy`, `InternalApiKeyProvider`, `InternalServiceRequestSigner`, `InternalServiceOnlyFilter`, `RedisDataProtectionXmlRepository`

## Invariants
- **Startup Key Safety**: `IdEncryptionService` rejects null/short keys (`< Math.Max(32, MinimumKeyLength)`) and known placeholder fragments in Production (`RejectPlaceholderKeysInProduction`) at startup.
- **Multi-Provider Sequence Atomicity**: `SequenceGenerator` executes durable tenant/period-partitioned sequence allocation across SQL Server, PostgreSQL, and Oracle via `CoreSequenceCounters` (handling `OracleUniqueConstraintErrorNumber = 1` race retries) with optional `ICacheService` + `IDistributedLock` fallback for unit isolation.
- **Notification Scope & Preference Safety**: `NotificationService` verifies tenant membership via `INotificationDbContext.IsRecipientInTenantScopeAsync`, persists `NotificationDispatchRecord` for retry-safe idempotency, honors `NotificationPreference` / Quiet Hours (with security alert bypass), and dispatches via `NotificationHub` and `IEmailQueue`.
- **Single QR & Receipt Purger**: `QrCodeGenerator` is the single platform `QRCoder` PNG data-URI emitter; `RegisteredModuleReceiptPurger` purges expired `ModuleIdempotencyReceipt` rows across every context registered via `AddModuleReceiptContext<TDbContext>()` (using `ExecuteDeleteAsync` on relational providers).

## Side Effects
- Executes EF Core migrations and DML against the `"core"` schema (`CoreSequenceCounters`) and registered module `ModuleIdempotencyReceipt` tables; pushes SignalR messages via `IHubContext<NotificationHub, INotificationHubClient>`; enqueues Hangfire/email jobs and writes Redis keys (`ICacheService`, DataProtection XML).

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/Core.Application.Tests/Core.Application.Tests.csproj`
