# Communication.Infrastructure

## Overview
Multi-provider EF Core persistence (`communication` schema), Email/SMS transport adapters, built-in SCRIPE email template service, retry/cleanup workers, and PBAC/menu/feature providers for Communication.

## Interface
- **DI Composition (`./DependencyInjection.cs`)**: `AddCommunicationModule(IServiceCollection, IConfiguration, IHostEnvironment?)` — registers `AddCommunicationApplication`, multi-provider `CommunicationDbContext` (`SqlServerCommunicationDbContext`, `OracleCommunicationDbContext`, `PostgreSqlCommunicationDbContext`), `AddOutboxProcessing<CommunicationDbContext>()`, `AddModuleReceiptContext<CommunicationDbContext>("Communication")`, repositories (`MessageTemplateRepository`, `MessageTemplateVersionRepository`, `SentEmailLogRepository`, `SentSmsLogRepository`, `ChannelConfigurationRepository`, `DeliveryAttemptRepository`), `EmailSettings` / `SmsSettings`, `ITemplateRenderer` -> `TemplateRenderer`, `EmailJobProcessor`, `IScripeEmailTemplateService` -> `ScripeEmailTemplateService`, `IEmailSender` (`ResendEmailSender` | `SmtpEmailSender` | `DevEmailSender`), `ISmsSender` (`TwilioSmsSender` | `DevSmsSender` | `DisabledSmsSender`), `ICommunicationUnitOfWork`, `IAutoRegisteredJob` workers (`CommunicationSoftDeleteCleanupJob`, `MessageRetryJob`), `CommunicationModuleRegistration` (`/api/v1/communication`), seeders (`CommunicationModuleSeeder`, `CommunicationDevDataSeeder`, `MessageTemplateSeeder`), and providers (`CommunicationPermissionProvider`, `CommunicationMenuProvider`, `CommunicationFeatureProvider`)
- **Persistence (`./Persistence/`)**: `CommunicationDbContext` (`ModuleName = "Communication"`, `Schema = "communication"`, `IncludeOutboxInMigrations = true`, `ApplyTenantFilters`), `ProviderDbContexts.cs`, `CommunicationUnitOfWork`, repositories, configurations, seeders
- **Services & Settings (`./Services/`, `./Settings/`)**: `ResendEmailSender`, `SmtpEmailSender`, `DevEmailSender`, `TwilioSmsSender`, `DevSmsSender`, `DisabledSmsSender`, `ScripeEmailTemplateService` (core/commercial/security templates), `EmailSettings`, `SmsSettings`
- **Background Jobs (`./BackgroundJobs/`)**: `MessageRetryJob`, `CommunicationSoftDeleteCleanupJob`

## Invariants
- **Multi-Tenant DB-RLS Isolation Contract (`communication` schema, `CommunicationDbContext`, 9/9 RLS-protected)**:
  - **`StrictTenant` (2, non-nullable `Guid TenantId`)**: `ChannelConfiguration` (`channel_configurations`), `SentSmsLog` (`sent_sms_logs`) — `tenant_id = current_tenant_id` on `USING` and `WITH CHECK`.
  - **`HybridStrict` (1, nullable `Guid? TenantId`)**: `SentEmailLog` (`sent_email_logs`) — strict `(is_platform AND tenant_id IS NULL) OR (current_tenant_id IS NOT NULL AND tenant_id = current_tenant_id)`.
  - **`HybridGlobalInheritedRead` (1, nullable `Guid? TenantId`)**: `MessageTemplate` (`message_templates`) — `SELECT` allows inherited `tenant_id IS NULL` platform templates (matching `MessageTemplateRepository`), while `INSERT/UPDATE/DELETE` stay strictly tenant-fenced.
  - **`ChildParentScoped` (2)**: `DeliveryAttempt` (`delivery_attempts`, FK `SentEmailLogId` -> `SentEmailLog`) and `MessageTemplateVersion` (`message_template_versions`, FK `TemplateId` -> `MessageTemplate`) — parent-join `EXISTS` RLS matching parent tier semantics.
  - **Shared Infrastructure (3)**: `OutboxMessage` (`outbox_messages`, `OutboxWriteAppend`), `InboxMessage` (`inbox_messages`, `PlatformOnly`), `ModuleIdempotencyReceipt` (`idempotency_receipts`, `PlatformInfraTenantScoped` with `Guid.Empty` platform sentinel).
- **Provider Fail-Closed Guards**: Non-Development environments throw on unsupported `Email:Provider`, and `DevSmsSender` is blocked outside Development/Testing (falling back to `DisabledSmsSender`).
- **Zero Peer `<ProjectReference>`**: References only `Communication.Application` and `Core.Infrastructure`.

## Side Effects
- Persists messaging artifacts and outbox rows in `"communication"` across SQL Server, PostgreSQL, and Oracle; dispatches outbound HTTP/SMTP requests to Resend, SMTP relays, and Twilio; retries failed deliveries via `MessageRetryJob`.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
