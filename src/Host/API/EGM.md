# SCRIPE Host API (`SCRIPE-Backend/src/Host/API`)

## System Overview
The composition root, HTTP/SignalR host, reverse-proxy gateway host, and headless operational CLI runner for the SCRIPE modular monolith (.NET 10, ASP.NET Core, AstraFlow). `Program.cs` stays intentionally minimal (~53 lines) by delegating startup, service registration, post-build initialization, headless CLI modes, and the 29-stage security/HTTP middleware pipeline to modular extension classes under `Extensions/`.

The host enforces two non-negotiable platform boundaries:
1. **Strict Multi-Tenant Request Isolation**: Every authenticated request passes through `TenantContextMiddleware` before authorization and controller dispatch, binding verified tenant context, drill-down grants, or standing `TenantMembership` switch scopes into `HttpContext.Items` so downstream handlers and database RLS session variables cannot be spoofed.
2. **Dual-Role Runtime vs. Migrator Separation**: Normal HTTP/worker traffic connects via `Database:ConnectionString` under the restricted `scripe_app` role (transaction-mode pooled), whereas DDL migrations, database seeding, catalog sync, and RLS provisioning execute exclusively over `Database:MigrationConnectionString` as `scripe_migrator` (direct session mode).

## Subdirectories & System Boundaries

| Directory / File | Architectural Role & Contracts |
|---|---|
| `Program.cs` | Composition root orchestrating `ConfigureHostDefaults` -> `RegisterCoreServices` -> `RegisterModules` -> `RegisterAdditionalServices` -> `RegisterCatalogServices` -> `Build` -> `InitializePostBuild` -> `AbortIfUnsafeCliSeedingAsync` -> `ExecutePreDbCatalogModeAsync` -> `ExecuteCliRlsModeAsync` -> `InitializeDatabaseSchemasAsync` -> `ExecuteDbCatalogModeAsync` -> `ExecuteCliSeedModeAsync` -> `ConfigureMiddlewarePipeline` -> `Run`. |
| `Extensions/` | Host lifecycle and DI wiring: `MiddlewarePipeline.cs`, `PostBuildInitialization.cs`, `SecretValidationExtensions.cs`, `SeedingExtensions.cs`, `CatalogCliExtensions.cs`, `RlsHostCliExtensions.cs`, `CoreServiceRegistration.cs`, `ModuleRegistration.cs`, `AdditionalServiceRegistration.cs`, `SecurityConfiguration.cs`, `RateLimitingConfiguration.cs`, `CorsConfiguration.cs`, `BackgroundJobsConfiguration.cs`, `HealthCheckExtensions.cs`, `SignalRConfiguration.cs`, `GatewayConfiguration.cs`, `DataProtectionConfiguration.cs`, `EncryptedGuidModelBinder.cs`, `ErrorResultExtensions.cs`, `ModuleControllerFeatureProvider.cs`. |
| `Middleware/` | Ordered HTTP security & platform middleware: `TenantContextMiddleware.cs`, `GlobalExceptionMiddleware.cs`, `CorrelationIdMiddleware.cs`, `CloudflareOriginVerificationMiddleware.cs`, `CookieAuthMiddleware.cs` (+ `SessionRelayAuthenticator.cs`), `ApiKeyUsageMiddleware.cs`, `CsrfMiddleware.cs`, `InputSanitizationMiddleware.cs`, `TrustedCidrEnforcementMiddleware.cs`, `MustChangePasswordMiddleware.cs`, `RequireMfaEnrollmentMiddleware.cs`, `ReplayProtectionMiddleware.cs`, `IdempotencyMiddleware.cs`, `FieldProjectionMiddleware.cs`, `RequestLoggingMiddleware.cs`, `CacheHeadersMiddleware.cs`, `ETagMiddleware.cs`. |
| `Controllers/` | Module-exposed and host-level REST controllers (filtered dynamically by `ModuleControllerFeatureProvider` when `MODULE_NAME` isolates a single module). |
| `Catalog/` | Essential catalog discovery, drift detection, and sync services (`EssentialCatalogDiscoveryService`, `EssentialCatalogDiffService`, `EssentialCatalogSyncService`, `EssentialCatalogModels`). |
| `Seeding/` | Host-level UAT environment orchestrators (`AcademyUatEnvironmentProvisioner.cs`). |
| `Security/` | Edge and auth security primitives (`CloudflareOriginVerifier`, `CorsOriginValidator`, `DynamicVerifiedCorsPolicyProvider`, `DistributedRateLimitStore`, `AuthLogoutScopeHelper`, `OidcInteractiveUrlResolver`, `OnboardingSessionGuard`). |
| `Health/` | Liveness (`/health`) and readiness (`/health/ready`) health check probes (`HealthChecks.cs`). |
| `FileHost/`, `Filters/`, `Handlers/`, `Helpers/`, `Serialization/` | Gated static asset helpers, action/exception filters, host AstraFlow handlers, JSON converters, and `SecureIdEncryptResolver` wiring. |

## Key Host Subsystems

### 1. 29-Stage Middleware Pipeline (`Extensions/MiddlewarePipeline.cs`)
The exact ordering in `ConfigureMiddlewarePipeline` is a security invariant:
1. `UseForwardedHeadersConfiguration` — Proxy/client IP normalization before logging, CIDR, or rate limiting.
2. `GlobalExceptionMiddleware` — Outermost structured error envelope (+ Dev-only Swagger and `/diagnostics/astraflow`).
3. `UseSecurityConfiguration` — Security response headers (HSTS, CSP, X-Frame-Options, etc.).
4. `UseCorrelationId` — Propagates/generates `X-Correlation-Id`.
5. `UseObservabilityMiddleware` — Tracing/metrics instrumentation.
6. `UseHttpsRedirection` (non-Development).
7. `UseResponseCompression`.
8. `UseRequestLocalization` (`en`, `ar`).
9. Gated `/api/files` static file serving — Restricted exclusively to `/api/files/tenant-logos` and `/api/files/email-images`, `image/*` MIME allowlist, path-traversal guard, and sandboxed CSP for SVG.
10. `UseCorsConfiguration` — Dynamic verified origin policy (`DynamicVerifiedCorsPolicyProvider`).
11. `UseCloudflareOriginVerification`.
12. Anonymous-only `UseResponseCaching` + `CacheHeadersMiddleware`.
13. `UseCookieAuth` — Cookie/session relay extraction (`CookieAuthMiddleware`).
14. `UseAuthentication` — JWT / API key / cookie principal hydration, followed immediately by `ApiKeyUsageMiddleware` (`14b`). Requests without an X-API-Key header continue to the next policy without resolving the optional Integrations context. Empty or multiple values return 401. A key presented without the required verification services returns 503 even when another principal is authenticated. Configured hosts retain creator, tenant, scope, field and usage checks. The API key must be unexpired at lookup and after permission resolution. If either expiry check reaches the UTC deadline, the host returns 401 without priming key permissions or dispatching the request. Counters already charged during verification are unchanged.
15. `UseRateLimitingConfiguration` — Partitioned by authenticated principal/tenant or client IP.
16. `UseCsrfProtection` — Double-submit CSRF enforcement on cookie-authenticated mutations.
17. `UseInputSanitization` + `TrustedCidrEnforcementMiddleware` (`17b`).
18. `MustChangePasswordMiddleware` — Blocks normal API access until forced password rotation completes.
19. `UseTenantContextValidation` (`TenantContextMiddleware`) + `RequireMfaEnrollmentMiddleware` (`19b`).
20. `UseAuthorization` — 5-layer PBAC evaluation.
21. `UseBackgroundJobsConfiguration` (`/hangfire` with `HangfireDashboardAuthFilter`) + `RegisterRecurringJobs`.
22. `UseReplayProtection`.
23. `UseIdempotencyContext` — Binds ambient `Idempotency-Key` header for `IIdempotentCommand` handlers.
24. `FieldProjectionMiddleware` — Field-level security / restricted field projection.
25. `UseRequestLogging`.
26. `MapHealthCheckEndpoints` (`/health`, `/health/ready`).
27. `ETagMiddleware`.
28. `MapControllers`.
29. `MapPrometheusScrapingEndpoint("/metrics")` (`PlatformUserPolicy`), `MapSignalRHubs`, `UseGatewayConfiguration` (YARP).

### 2. Tenant Context & Drill-Down Validation (`Middleware/TenantContextMiddleware.cs`)
- Executes strictly **after** `UseAuthentication` / `ApiKeyUsageMiddleware` and **before** `RequireMfaEnrollmentMiddleware` and `UseAuthorization`.
- Clears `TenantContextRequestItemKeys` on every request to eliminate stale `HttpContext.Items` leakage.
- Pre-warms `IUserPermissionCache` (`GetPermissionsAsync` and `GetIsSystemProtectedUserAsync`) for authenticated operational `User` callers (`principal_type="user"`) so downstream authorization checks stay fast and consistent.
- When `X-Tenant-Context` is supplied:
  1. Decrypts the tenant ID via `IIdEncryptionService` (rejecting malformed or unencrypted tokens).
  2. Verifies target tenant liveness via `ITenantRepository.IsActiveTenantAsync` (rejecting suspended/deleted tenants).
  3. Authorizes cross-tenant context switching via one of two strict paths:
     - **Operational Drill-Down (`tenants.drill_down`)**: Validates descendant hierarchy via `ITenantHierarchyService`, time-boxed explicit grants via `ITenantContextGrantVerifier` (system-protected operational `User` callers), or operational scope grants via `IScopeGrantResolver` / `IOperationalScopeGrantRepository` (tenantless operational `User` callers).
     - **Standing Membership Switch (`identity_context.switch`)**: Resolves active `TenantMembership` via `ITenantMembershipContextResolver` and scopes `EffectiveRoles`, `EffectivePermissions`, `EffectivePermissionScopes`, and `EffectiveRestrictedFields` into `HttpContext.Items`.

### 3. Post-Build Initialization (`Extensions/PostBuildInitialization.cs`)
- Configures `SecureIdEncryptResolver` for encrypted GUID JSON serialization.
- Initializes `IWebhookEventCatalog` and `IEntityTypeCatalog`.
- Registers every `IModuleRegistration` into `ModuleRegistry`.
- Runs `AstraFlowStartupDiagnostics.RunAndLog` to verify CQRS handler and pipeline integrity.
- Emits critical startup safety alerts if `IFeatureChecker` falls back to `NoOpFeatureChecker`, `IPublicEditionProvider` falls back to `NoOpPublicEditionProvider`, or `MODULE_NAME` isolates a topology incompatible with public signup.
- `InitializeDatabaseSchemasAsync` executes `EnsureSchemaCreatedAsync` per active module and provisions outbox/inbox tables via `OutboxTableInitializer`.

### 4. Headless CLI Modes (`SeedingExtensions.cs`, `CatalogCliExtensions.cs`, `--rls-*`)
The host binary doubles as a headless operational CLI invoked by `scripe-cli` and CI/CD pipelines (exiting cleanly before `app.Run()`):
- **Seeding (`Extensions/SeedingExtensions.cs`)**:
  - `AbortIfUnsafeCliSeedingAsync(args)` runs **before** any DB connection via `SeedingEnvironmentGuard.EnsureNoForbiddenFlagsInProduction` — fail-closed if `--dev`, `--reset`, or `--reseed` is passed in Production.
  - `--seed*` executes `DatabaseSeeder.ExecuteAsync` (production `IModuleSeeder` and non-prod `IModuleDevDataSeeder`).
  - `--seed-uat-academy` executes `AcademyUatEnvironmentProvisioner` for deterministic Academy UAT environments.
- **Essential Catalog (`Extensions/CatalogCliExtensions.cs`)**:
  - `--catalog-discover` (pre-DB), `--catalog-diff` (`--fail-on-drift`), and `--catalog-sync` (`--prune-orphans`, `--dry-run`, `--json`, `--catalog-out`).
- **Database RLS Operations (`Extensions/RlsHostCliExtensions.cs`, `--rls-*`, invoked by `scripe db rls`)**:
  - `--rls-status` (`--module=<Mod>|--all`, `--env=<env>`, `--json`): Reports active runtime role posture (`rolsuper`, `rolbypassrls`), enforcement mode, and per-table policy coverage across all 22 EF Core DbContext schemas.
  - `--rls-apply` (`--mode=off|audit|enforce`, `--module=<Mod>|--all`, `--dry-run`, `--confirm`, `--json`): Idempotently applies multi-DB RLS policies and `FORCE ROW LEVEL SECURITY` via the migrator connection (`Database:MigrationConnectionString`).
  - `--rls-verify` (`--module=<Mod>|--all`, `--env=<env>`, `--json`): Verifies least-privilege runtime role invariants, 100% tenant table coverage across all 22 DbContext schemas, and executes fail-closed canary cross-tenant probes.
  - `--rls-setup-dev-role` (`--app-role`, `--migrator-role`, `--app-password`, `--migrator-password`, `--dry-run`): Provisions non-production `scripe_app` and `scripe_migrator` roles across all 22 EF Core module schemas plus `hangfire` (permanently blocked in Production).

### 5. Secret Validation (`Extensions/SecretValidationExtensions.cs`)
- Enforces fail-fast startup validation in all non-Development environments:
  - Rejects missing, placeholder (`change-this*`, `your-*`, etc.), or short (`< 32` chars) values for `Jwt:Secret`, `IdEncryption:Key`, `Database:ConnectionString`, `Csrf:Secret`, `Verification:VerifierKey`, `SignupSecurity:HmacKey`, and `Security:InternalApiKey`.
  - Rejects any secret or connection string committed into `appsettings.Production.json` (`ForbiddenProductionSettingsKeys`, `Database:Modules:*:ConnectionString`, `Database:MigrationConnectionString`).
  - Validates `CentralFederationSecretValidator`, Redis `DistributedLock` credentials, SMS provider secrets, and RabbitMQ credentials when enabled.

## Multi-Tenant DB-RLS Isolation Contract & Dual-Role Architecture
- **Runtime Role (`Database:ConnectionString` -> `scripe_app`)**:
  - Used by all HTTP request handlers, SignalR hubs, and runtime EF Core DbContexts.
  - MUST be a least-privilege role: PostgreSQL `rolsuper = false` and `rolbypassrls = false`, SQL Server non-`sysadmin`/non-`db_owner` without `ALTER ANY SECURITY POLICY`, Oracle without `EXEMPT ACCESS POLICY`.
  - PostgreSQL transaction-pooled connections (Supavisor `:6543`) MUST set `No Reset On Close=true;Max Auto Prepare=0` so transaction-local `pg_catalog.set_config('app.current_tenant_id' | 'app.is_platform' | 'app.rls_bypass' | 'app.allowed_tenant_ids' | 'app.home_tenant_id', ..., true)` contexts stamped via `RlsDbTransactionInterceptor` and `RlsDbCommandInterceptor` (and connection-level stamping/clearing via `RlsDbConnectionInterceptor` on SQL Server/Oracle) never leak across pooled checkouts.
  - Verified at startup across all registered module runtime connections by `RlsRuntimeRoleVerifier` (`EnforcementMode = Enforce` default across all environments; startup fails closed if the runtime role can bypass RLS unless `AllowUnrestrictedRuntimeRoleInDevelopment = true` in Development).
- **Migrator Role (`Database:MigrationConnectionString` -> `scripe_migrator`)**:
  - Used exclusively for EF Core migrations, `EnsureSchemaCreatedAsync`, `OutboxTableInitializer`, Hangfire schema preparation, database seeders (`DatabaseSeeder` / `GuardianTriggerSeeder`), and `--rls-apply` over direct session-mode connections (PostgreSQL `:5432`).
  - **NEVER** embedded in `appsettings.Production.json` or used for standard API traffic (enforced by `SecretValidationExtensions` and `arch-check` `BE-045`).

## Global Invariants
1. **Middleware Order Is Immutable**: `TenantContextMiddleware` MUST run after `UseAuthentication` and before `UseAuthorization`; `GlobalExceptionMiddleware` MUST remain inside `UseForwardedHeadersConfiguration` and outside all auth/business middleware.
2. **Fail-Closed Seeding & Secrets**: Unsafe seeding flags and missing/placeholder secrets MUST abort process startup before listening on any port.
3. **Zero Unauthenticated Static Leaks**: `/api/files` serves only `tenant-logos` and `email-images` with strict `image/*` MIME validation and SVG CSP sandboxing.
4. **No `AddDbContextPool`**: DbContext pooling is prohibited (`BE-044`) so scoped `TenantContext` and RLS connection state never bleed across requests.
5. **Dual-Principal Isolation & Pre-Start Cookie Eviction**: Operational `User` (`principal_type="user"`) and `CustomerAccount` (`principal_type="customer_account"`) enforce strict policy separation (`[OperationalUserOnly]`, `[CustomerAccountOnly]`, `[PluginTokenOnly]`, replacing `[UserOnly]`), `OidcClientController` `/providers/user` lockstep route, `/auth/customer-account/*` + read-only `/customer-accounts/current` allowlists in `MustChangePasswordMiddleware`/`RequireMfaEnrollmentMiddleware`, and `CookieAuthMiddleware` buffering so `ClearRefreshTokenCookie` emits `Max-Age=0` headers strictly before `Response.HasStarted`.

## Global Side Effects
- Binds HTTP/HTTPS/SignalR/YARP gateway listeners (`:5035` in dev), Hangfire recurring job schedulers, and Prometheus `/metrics` endpoint.
- Executes schema initialization (`EnsureSchemaCreatedAsync`) and outbox/inbox table creation on startup (or via migrator CLI modes).
- Writes structured logs (`Logs/`), distributed rate-limit counters, audit logs, and user permission caches.

## System Verification
- Build host & all modules: `scripe build backend`
- Run integration & security suites: `scripe test backend`
- Verify RLS role posture, coverage, and fail-closed isolation:
  - `scripe db rls status --all`
  - `scripe db rls verify --all`
- Run architecture & security gates (`BE-043`, `BE-044`, `BE-045`): `scripe arch-check --target backend`
