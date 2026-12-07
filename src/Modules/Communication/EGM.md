# Communication Blueprint

## System Overview
Sovereign outbound messaging module (`net10.0`) owning versioned message templates, email/SMS delivery logs, per-tenant channel configurations, delivery attempt history, template rendering, and pluggable Email (`Resend`, `Smtp`, `Dev`) and SMS (`Twilio`, `Dev`, `Disabled`) senders.

## Subdirectories & System Boundaries
- **Communication.Domain**: [./Communication.Domain/EGM.md](./Communication.Domain/EGM.md) - Module-owned entities (`ChannelConfiguration`, `DeliveryAttempt`, `MessageTemplateVersion`, `SentSmsLog`), enums (`DeliveryStatus`, `TemplateCategory`, `TemplateStatus`), domain events, and repository contracts (complementing Core-owned `MessageTemplate` and `SentEmailLog`).
- **Communication.Application**: [./Communication.Application/EGM.md](./Communication.Application/EGM.md) - Template publish/archive command handlers, email image/attachment upload commands + validators, `ICommunicationUnitOfWork`, and cross-module `CommunicationEntityTypeCatalog` / `CommunicationEntityExistenceChecker`.
- **Communication.Infrastructure**: [./Communication.Infrastructure/EGM.md](./Communication.Infrastructure/EGM.md) - Multi-provider `CommunicationDbContext` (`"communication"` schema), Email/SMS sender adapters, `ScripeEmailTemplateService`, `MessageRetryJob` & `CommunicationSoftDeleteCleanupJob`, 3-TX receipts, and PBAC/menu/feature providers.

## Global Invariants
- **Multi-Tenant DB-RLS Isolation Contract**:
  - **Schema & DbContext**: `"communication"` schema via `CommunicationDbContext` (`SqlServerCommunicationDbContext`, `OracleCommunicationDbContext`, `PostgreSqlCommunicationDbContext`) with `ApplyTenantFilters(modelBuilder)` and `IncludeOutboxInMigrations = true` (9 mapped entities total, 9/9 RLS-protected).
  - **`StrictTenant` (2, non-nullable `Guid TenantId`)**: `ChannelConfiguration` (`channel_configurations`), `SentSmsLog` (`sent_sms_logs`) — strict `tenant_id = current_tenant_id` for `USING` and `WITH CHECK`.
  - **`HybridStrict` (1, nullable `Guid? TenantId`)**: `SentEmailLog` (`sent_email_logs`, entity defined in `Core.Domain.Entities`) — strict platform-or-tenant isolation.
  - **`HybridGlobalInheritedRead` (1, nullable `Guid? TenantId`)**: `MessageTemplate` (`message_templates`, entity defined in `Core.Domain.Entities`) — `SELECT` permits caller tenant + `tenant_id IS NULL` platform templates (matching `MessageTemplateRepository`), while `INSERT/UPDATE/DELETE` stay strictly tenant-fenced.
  - **`ChildParentScoped` (2)**: `DeliveryAttempt` (`delivery_attempts`, FK `SentEmailLogId` -> `SentEmailLog`) and `MessageTemplateVersion` (`message_template_versions`, FK `TemplateId` -> `MessageTemplate`) — parent-join `EXISTS` RLS preserving parent tier semantics (including global-inherited read on `MessageTemplateVersion`).
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Fail-Closed Delivery Providers**: Production rejects unknown email providers and defaults unconfigured SMS to `DisabledSmsSender`; `DevEmailSender` / `DevSmsSender` are restricted to Development/Testing environments.
- **Zero Peer `<ProjectReference>`**: Exposes delivery strictly via `Core.Application.Abstractions` (`IEmailSender`, `ISmsSender`, `ITemplateRenderer`, `IEntityTypeCatalog`).

## Global Side Effects
- Persists templates, versions, delivery logs, attempts, and outbox rows in `"communication"` across SQL Server, PostgreSQL, and Oracle; makes outbound HTTP/SMTP calls to Resend, SMTP servers, and Twilio; schedules `MessageRetryJob` and `CommunicationSoftDeleteCleanupJob`; registers `/api/v1/communication`.

## System Verification
- Run: `scripe build backend`
- Run: `scripe arch-check --target backend`
- Run: `scripe db diff --all-providers`
- Run: `dotnet test SCRIPE-Backend/tests/Communication.Application.Tests/Communication.Application.Tests.csproj`
