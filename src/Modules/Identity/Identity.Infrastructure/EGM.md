# Identity.Infrastructure

## Overview
Multi-provider EF Core persistence (`identity` schema + OpenIddict), centralized audit/notification stores, database guardian triggers, JWT/OIDC/SAML/FIDO2/PAT authentication, DataExchange/DSR providers, seeders, and background jobs for Identity (`net10.0`).

## Interface
- **DI Composition (`./DependencyInjection*.cs`)**: `AddIdentityModule(IServiceCollection, IConfiguration, IHostEnvironment)` composing `AddIdentityApplication`, `AddIdentityPersistence`, `AddIdentityRepositories`, `AddIdentityServicesAndJobs`, `AddIdentityComplianceServices`, `AddIdentityAuthentication`, `AddIdentityProvidersAndSeeders`, and `AddIdentityCrmIntegrations`
- **Persistence (`./Persistence/`)**: `IdentityDbContext` (`IdentityDbContext.cs`, `IdentityDbContext.DbSets.cs`, `IdentityDbContext.Indexes.cs`, `IdentityDbContext.NotificationQueries.cs`; implements `IAuditDbContext`, `INotificationDbContext`; schema `"identity"`; `UseOpenIddict()`), provider subclasses (`SqlServerIdentityDbContext`, `PostgreSqlIdentityDbContext`, `OracleIdentityDbContext`), `IdentityUnitOfWork`, `AddOutboxProcessing<IdentityDbContext>()`, `AddModuleReceiptContext<IdentityDbContext>("Identity")`, repositories, and seeders (`DatabaseSeeder`, `IdentityDevDataSeeder`, `GuardianTriggerSeeder.*.cs`, `PermissionSeeder`, `RoleAndAdminSeeder`, `WorkspaceSeeder`, `MenuItemSeeder`, `IdentityTenantBackfillSeeder`, `ScripeInternalTenantSeeder`)
- **Security & Auth Services (`./Services/`, `./Settings/`)**: `JwtService`, `PasswordHasher`, `OtpService`, `TfaService`, `Fido2PasskeyService`, `SudoService`, `ExternalAuthService` (Google/Microsoft/Apple/Facebook), `OidcClientService` (SSRF-guarded), `SamlClientService`, `SamlServerService`, `OperationalScopeAccessResolver`, `ScopeGrantResolver`, `TenantContextGrantVerifier`, `TenantMembershipContextResolver`, `TenantHierarchyService`, `TenantGuardianService`, `AdminPermissionCache`, `AccountRevocationCache`, `WebhookDeliveryEngine` / `WebhookService` (SSRF-guarded `"WebhookDelivery"` client)
- **Cross-Module Contracts, Compliance & DataExchange (`./Services/`, `./Compliance/`, `./DataExchange/`)**: `UserReader` (`IUserReader`), `CustomerAccountReader` (`ICustomerAccountReader`), `UserSovereignContextContractService` (`IUserSovereignContextContract`), `UserInfoResolver` (`IUserInfoResolver`), `CustomerAccountInfoResolver` (`ICustomerAccountInfoResolver`), `UserCidrAllowlistService` (`IUserCidrAllowlistEvaluator`), `UserSecurityService` (`IUserSecurityService`), `TenantProvisioner`, `TenantInfoResolver`, `PermissionReader`, `TenantPermissionManager`, `IdentityUserDataProvider`, `IdentityUserDataAnonymizer`, `IdentityUserDataRestrictor`, `IdentityDsrSubjectOwnershipVerifier`, `UserDataExchangeProvider`, `CustomerAccountDataExchangeProvider`
- **Providers & Jobs (`./Providers/`, `./BackgroundJobs/`)**: `IdentityPermissionProvider`, `IdentityMenuProvider`, `IdentityFeatureProvider`; 9 `IAutoRegisteredJob` workers (`EmailProcessingJob`, `WebhookRetryJob`, `WebhookLogCleanupJob`, `IdentitySoftDeleteCleanupJob`, `AuthSessionCleanupJob`, `AuditArchivalJob`, `SignupSessionCleanupJob`, `PendingSignupReaperJob`, `TenantDomainRevalidationJob`)

## Multi-Tenant DB-RLS Isolation Contract
- **Schema & Context**: `"identity"` schema via `IdentityDbContext` (52 entities across PG/SQL/Oracle, 52/52 RLS-protected, `ApplyTenantFilters(modelBuilder)`).
- **`StrictTenant` (5)**: `operational_scope_grants`, `tenant_domains`, `tenant_permissions`, `tenant_settings`, `customer_accounts`.
- **`HybridStrict` with `AllowSovereignHomeTenant = true` (12)**: `users`, `user_delegations`, `user_preferences`, `user_roles`, `user_security_profiles`, `user_workspace_pins`, `personal_access_tokens`, `device_registrations`, `refresh_tokens`, `otp_codes`, `user_passkeys`, `scope_grants`.
- **`HybridStrict` (8)**: `audit_logs`, `identity_providers`, `notification_dispatches`, `o_auth_applications`, `user_notifications`, `qr_login_sessions`, `settings_audit_logs`, `signup_sessions`.
- **`HybridGlobalInheritedRead` (2)**: `roles`, `user_groups` — `SELECT` includes `tenant_id IS NULL` global/system records; DML writes require caller-owned `tenant_id`.
- **`CrossTenantIdentity` (2, `AllowSovereignHomeTenant = true`)**: `password_reset_tokens` (`ScopedTenantId` + `AllowedTenantIdsJson` for pre-auth multi-workspace recovery) and `tenant_memberships` (`MemberTenantId` for cross-tenant standing grants).
- **`ChildParentScoped` (11)**: `user_group_memberships`, `user_workspace_entry_preferences`, `external_logins` (dual parent `User`/`CustomerAccount`), `notification_preferences` (dual parent `User`/`CustomerAccount`), `password_histories` (dual parent `User`/`CustomerAccount`), `role_menu_items`, `role_permissions`, `role_workspace_entry_policies`, `user_group_restrictions`, `user_group_roles`, `web_authn_challenges` (`AllowPlatformScope = false`; nullable `UserId` denied outside `PreAuthLookup`/bypass).
- **`PlatformOnly` (3 domain + 1 `InboxMessage` = 4)**: `OpenIddictApplications`, `OpenIddictAuthorizations`, `OpenIddictTokens`, `inbox_messages`.
- **`PlatformGlobalWriteFenced` (6)**: `tenants`, `menu_items`, `permissions`, `system_settings`, `workspaces`, `OpenIddictScopes`.
- **Other Shared Infrastructure (2)**: `outbox_messages` (`OutboxWriteAppend`), `idempotency_receipts` (`PlatformInfraTenantScoped`).
- **Pre-Auth & Scoped Elevation**: Anonymous login, 2FA/OTP, passkey/QR/magic-link, SSO/OIDC/SAML callbacks, custom-domain resolution, PAT auth, signup, middleware identity resolution, audit writes, and `DatabaseSeeder` MUST acquire explicit `IRlsElevationScope` (`PreAuthLookup`, `IdentityResolution`, `AuditWrite`, `SystemSeeder`, `SovereignSelfAccount`).
- **Guardian Trigger Hardening (`GuardianTriggerSeeder.Postgres.cs`)**: All 6 PL/pgSQL functions (`tr_guardian_admin_delete_fn` on `identity.users`, `tr_guardian_role_delete_fn` on `identity.roles`, `tr_guardian_roleperm_insert_fn`, `tr_guardian_roleperm_delete_fn`, `tr_guardian_tenant_delete_fn`, `tr_guardian_tenant_update_fn`) declare `SET search_path = ''` and schema-qualify all table references; `tr_guardian_roleperm_*_fn` run `SECURITY INVOKER` and rely on `identity.roles` being `HybridGlobalInheritedRead` under `scripe_app`.

## Invariants
- **Automatic Refresh Token Hashing**: `IdentityDbContext.SaveChanges[Async]` SHA-256 hashes `RefreshToken.Token` and `ReplacedByToken` before persistence (idempotent for 64-char hex digests).
- **Multi-Provider Concurrency & OpenIddict Parity**: `IConcurrencyAwareEntity.RowVersion` is configured as 16-byte client-managed concurrency tokens across all 3 providers; Oracle maps OpenIddict payload/property fields to `NCLOB`.
- **SSRF-Safe Outbound Auth & Webhooks**: `OidcClientService` and `"WebhookDelivery"` HTTP clients enforce `SsrfSafeHttpClientHandlerFactory` (`allowPrivateNetworks: false`).
- **Zero Peer `<ProjectReference>`**: `Identity.Infrastructure.csproj` references only `Identity.Application.csproj` and `Core.Infrastructure.csproj`.

## Side Effects
- Executes EF migrations, guardian trigger DDL, and startup seeding in `"identity"` across SQL Server, PostgreSQL, and Oracle; dispatches outbound OIDC/webhook HTTP requests; schedules 9 background jobs; mutates Redis permission/revocation caches.

## Verification
- Run: `scripe build backend`
- Run: `scripe db diff --all-providers`
- Run: `scripe arch-check --target backend`
- Run: `dotnet test SCRIPE-Backend/tests/Identity.Application.Tests/Identity.Application.Tests.csproj`
