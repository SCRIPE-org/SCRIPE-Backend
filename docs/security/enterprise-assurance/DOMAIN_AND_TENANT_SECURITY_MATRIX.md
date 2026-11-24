# SCRIPE Domain & Tenant Security Matrix

> **Owner:** `sec-tenant` (Tenant Isolation & Multi-Domain Authorization)  
> **Scope:** All 19 SCRIPE backend modules (`Core` + 18 sovereign domain modules), `admin.scripe.org`, `*.admin.scripe.org`, verified/unverified/disabled/reassigned custom domains, `auth.scripe.org`, and `api.scripe.org`.  
> **Assurance Baseline:** Zero secrets, zero live tokens, 100% evidence-backed against committed code on `SCRIPE-Backend` (`feat/central-identity-federation`).

---

## 1. Multi-Domain Trust & Boundary Matrix

| Host / Surface | Trust Tier | Resolution Gate | CORS / Cookie / Redirect Policy | Hardening Commit |
|---|---|---|---|---|
| `admin.scripe.org` | Platform Control Plane | Reserved platform host; rejected in `TenantDomain` creation/update (`AddTenantDomainCommandHandler.Validation.cs`, `UpdateTenantDomainCommandHandler.cs`) | Exact allowlisted origin, `SameSite` + `__Host-` / `HttpOnly` auth cookies, strict `PlatformAdminOnly` policies | `9fffee765` |
| `*.admin.scripe.org` (`Type = "auto"`) | Auto-Provisioned Tenant Subdomain | Active, non-deleted, non-suspended tenant; `Type == "auto"` preserved across verification; auto-promoted fallback if primary custom domain is deleted | Dynamically emitted into verified CORS origin cache with `SupportsCredentials` preserved (`DynamicVerifiedCorsPolicyProvider.cs`) | `9fffee765` |
| Verified Active Custom Domain (`IsVerified && IsActive && !IsDeleted`) | Tenant Branded Domain | Strict ASCII RFC 1123 FQDN (`TenantDomain.cs`, rejecting IDN homographs, IP literals, numeric TLDs, `localhost`/`local`/`internal`/`arpa`/`lan`/`test`/`example`), mandatory exact case-sensitive TXT DNS ownership after RFC 1035 multi-chunk normalization (`DnsVerificationService.cs`); CNAME is routing/advisory only | Dynamic CORS policy mirrors base `SupportsCredentials`; `RedirectTo` restricted to active verified domains owned by the same tenant with circular-loop rejection; CORS cache evicted on delete/update | `9fffee765` |
| Unverified / Disabled / Soft-Deleted / Reassigned Custom Domain | Untrusted | Fail-closed `404`/generic resolution in `ResolveTenantByDomainQueryHandler.cs` (`IsVerified && IsActive && !IsDeleted`, trailing-dot normalized, `StatusReason` scrubbed); disabled domains cannot verify or become primary; resurrection resets `IsActive = true` | Never admitted to dynamic CORS allowlist; evicted immediately from `IVerifiedDomainCache` on disable/delete | `9fffee765` |
| `auth.scripe.org` / IdP Hosts | Central Identity Federation | Reserved host guard blocks `OpenIddict:Issuer`, `Saml:SpBaseUrl`, `CentralAuthHost`, and CNAME target from tenant domain registration; `*.localhost` restricted to Development environment only | Fail-closed ASP.NET Core `FallbackPolicy` (`1c01a2843`), `no-store` auth headers (`950fca865`), `"public-discovery"` RL on pre-auth branding/discovery (`CustomizationController.cs`, `330795b63`, `9fffee765`) | `9fffee765`, `1c01a2843` |
| `api.scripe.org` | Shared Multi-Tenant API Gateway | Domain resolution NEVER substitutes for authorization; every authenticated request enforces JWT signature + account/tenant status + `X-Tenant-Context` middleware validation + PBAC + operational scope + FLS | `Vary: Origin`, exact verified origin reflection (`DynamicVerifiedCorsPolicyProvider.cs`), Kestrel server banner stripped + framing bounds (`118982aab`) | `9fffee765`, `118982aab` |

---

## 2. Newly Provisioned Tenant / Subdomain / Custom Domain Security Defaults

Every newly provisioned tenant, auto-subdomain, or custom domain inherits platform security controls automatically without manual operator intervention:

1. **Tenant Auto-Subdomain (`{slug}.admin.scripe.org`):** Inherited at provisioning with `Type = "auto"`, active verified status, automatic CORS admission via `IVerifiedDomainCache`, and primary fallback if all custom domains are removed (`RemoveTenantDomainCommandHandler.cs`).
2. **Custom Domain Lifecycle:** Enforces ASCII RFC 1123 FQDN validation (`TenantDomain.cs`), reserved/IdP host denylist (`AddTenantDomainCommandHandler.Validation.cs`), exact TXT ownership verification (`DnsVerificationService.cs`), same-tenant active `RedirectTo` enforcement (`UpdateTenantDomainCommandHandler.cs`), and automatic cache eviction (`IVerifiedDomainCache.EvictDomainAsync`).
3. **RBAC / FLS / Quota / Feature Isolation:** Provisioned tenants receive strictly tenant-scoped roles (`!PlatformOnly`), edition-entitled `TenantPermissions`, fail-closed `VenueOperatorScopeMode`, and zero cross-tenant membership or operational scope grants by default.
4. **Media & Storage Confinement:** Every tenant download and public download session (`DownloadService.cs`, `DownloadService.PublicSessions.cs`) is confined to dual canonical roots (`FileHost/` and `wwwroot/uploads/`) with deterministic SHA-256 deduplication (`download:public-session:{sha256}`).

---

## 3. Cross-Cutting Tenant, Branch, Scope & Subsystem Isolation Matrix

| Subsystem / Layer | Invariant & Deny-By-Default Control | Verified Fix / Evidence |
|---|---|---|
| **Compliance DSR (Subject Access / Erasure / Restriction)** | `IDsrSubjectOwnershipVerifier` (`IdentityDsrSubjectOwnershipVerifier`) verifies subject ownership against caller's `EffectiveTenantId`, blocks protected/platform admins from tenant DSRs, enforces ownership pre-execution in `DsrExecutionJob`, scopes all Identity/CustomFields/Compliance providers/anonymizers/restrictors by `Guid? tenantId`, revokes active `RefreshTokens`, and deletes tenant-scoped `ExternalLogins` | `b446a5575` + `9fffee765` (`105/105` DSR tests) |
| **EF Core Multi-Tenant Query Filters (`BaseDbContext` + `IntegrationsDbContext`)** | Every tenant-owned entity enforces `CurrentTenantId` isolation; `IntegrationsDbContext` enforces exact `(CurrentTenantId == null && log.Subscription.TenantId == null) || (CurrentTenantId != null && log.Subscription.TenantId == CurrentTenantId)` on `WebhookDeliveryLog` so tenant queries never read platform-global logs | `a3dc6f086` (`WebhookDeliveryLogTenantFilterTests`) |
| **Field-Level Security (FLS) & Multi-Permission Endpoints** | `EndpointResourceResolver.ResolveAll` unions `[Resource]` (action overrides class) + every distinct resource from all `[PermissionRequired]` attributes; `FieldProjectionMiddleware` and `RestrictedFieldsAuthorizationFilter` enforce the union; `FinanceAnalyticsController` carries both `finance.receivables.view` and `finance.payments.view` | `a3dc6f086` (`FieldProjectionMultiResourceFlsTests`, `FieldProjectionFileResponseGuardTests`) |
| **Entitlements, Billing, Analytics & Commissions** | `EntitlementsTenantAccessGuard` enforces `CanAccessTenantAsync`, membership-context exact match, platform-only checks (`GetBillingDashboard`, platform-wide `GetLtvByEdition`), and strict `IIdEncryptionService.TryDecrypt` (zero `Guid.TryParse` fallback to unfiltered global queries) across all clean handlers + `BillingController` | `a3dc6f086` (`EntitlementsTenantAccessIsolationTests`, `BillingControllerTenantGuardTests`) |
| **Data Exchange (`EfCoreEntityDataExchangeProviderBase`)** | `ApplyStrictTenantScope` replaces all 4 inline `ITenantAwareEntity` checks after `.IgnoreQueryFilters()` with `ITenantAwareEntity` + cached reflected `TenantId` (`Guid`/`Guid?`) expression predicates, failing closed with `InvalidOperationException` on tenantless entities (unless explicitly overriding `AllowTenantlessEntity => true`) or `Guid.Empty` | `a3dc6f086` (`EfCoreDataExchangeTenantScopeTests`) |
| **Tenant Switching & Standing `TenantMembership`** | `TenantMembershipContextResolver` strips `SUPER_ADMIN`/`SYSTEM_SUPER_ADMIN`/`PLATFORM_SUPER_ADMIN` AND any role with `Role.IsTenantSuperAdmin == true` in inherited membership roles, and preserves home-tenant `AdminUserGroups` FLS restrictions when inheriting home roles | Slice T4 (`OperationalScopeAndMembershipHardeningTests`) |
| **Operational Scope Grants (Site / Facility / Resource / TenantContext)** | `IOperationalScopeTargetOwnershipVerifier` (`SiteOperationalScopeOwnershipVerifier` in `OrganizationCore.Infrastructure`, `VenueOperationalScopeOwnershipVerifier` in `Venue.Infrastructure`) verifies target ownership fail-closed; `GrantOperationalScopeCommandHandler` blocks non-super-admin self-grant, enforces caller operational-scope ceiling via `IOperationalScopeAccessResolver`, restricts `TenantContext` eligibility to `IsProtected && IsSuperAdmin` or explicit `tenants.drill_down`, and bumps `IOperationalScopeCacheStampService` on grant & revoke | Slice T4 (`OperationalScopeAndMembershipHardeningTests`) |
| **SignalR Hubs (`AuditHub`, `NotificationHub`) & `NotificationService`** | Both `/hubs/audit` and `/hubs/notifications` enforce `CloseOnAuthenticationExpiration = true` (`SignalRConfiguration.cs`); `AuditHub` decrypts encrypted tenant IDs via `IIdEncryptionService` on HTTP SignalR transport (`AuditHub.TenantIdParser.cs`); `NotificationService` & `NotificationHub` enforce explicit `n.TenantId == tenantId` unread counts in background scopes | Slice T4 (`SignalRAndNotificationIsolationTests`) |
| **Cache Key Isolation & Invalidation (`CachingBehavior`)** | Keys include `t`, `u`, `a`, `h`, `m`, `imp`, `mcp`, `pat`, `opv` (`IOperationalScopeCacheStampService`), and `navv` stamps; exact-key invalidation (`CacheKeysToInvalidate`) evicts all user/actor variants within the affected tenant (`{key}::scope:t={tenant};`) without evicting foreign tenants | Slice T4 (`CachingBehaviorScopeAndInvalidationTests`) |
| **Plugins Token Exchange (`ExchangePluginTokenCommandHandler`)** | Verifies API key hash + active/non-deleted status, loads `PluginInstallation` (`Include`) verifying `Status == InstallationStatus.Active && !IsDeleted && TenantId == apiKey.TenantId`, and verifies owning tenant via `ITenantInfoResolver` (`IsActive && !IsSuspended && !IsDeleted`) before issuing plugin JWT (paired with `PluginTokenValidationGuard` + `ValidateAccountStatusAsync` plugin-JWT tenant check `88d921d3c`) | Slice T4 (`ExchangePluginTokenHealthSecurityTests`) |

---

## 4. Module Coverage Summary (All 18 Sovereign Modules + Core)

| Module | Primary Tenant Isolation Mechanism | Cross-Tenant / FLS / Operational Scope Controls Verified |
|---|---|---|
| `Core` | `BaseDbContext.ApplyTenantFilters`, `CachingBehavior` (`t`/`u`/`a`/`h`/`m`/`imp`/`mcp`/`pat`/`opv`), `EfCoreEntityDataExchangeProviderBase.ApplyStrictTenantScope` | Exact cache isolation + cross-user invalidation, SignalR expiration & encrypted `AuditHub` IDs, tenant-scoped `NotificationService` unread count, fail-closed DataExchange |
| `Identity` | `IdentityDbContext` + `TenantContextMiddleware` + `TenantMembershipContextResolver` + `OperationalScopeAccessResolver` | Custom domain TXT/FQDN/redirect/CORS hardening, `IsTenantSuperAdmin` strip + home FLS preservation, `GrantOperationalScope` ownership/ceiling/anti-self-grant/`IsProtected` gate, DSR anonymizer (`RefreshTokens` + `ExternalLogins`) |
| `Compliance` | `ComplianceDbContext` + `IDsrSubjectOwnershipVerifier` + `ComplianceTenantScopeHelper` | Tenant & protected-admin DSR isolation across submit/review/confirm/cancel/export + `DsrExecutionJob` pre-execution verification |
| `Entitlements` | `EntitlementsDbContext` + `EntitlementsTenantAccessGuard` + `[PlatformAdminOnly]` | `CanAccessTenantAsync`, membership exact-match, platform-scope guard, strict encrypted `TryDecrypt` across billing/analytics/features/commissions + `BillingController` boundary guard |
| `Integrations` | `IntegrationsDbContext` exact `WebhookDeliveryLog` filter + `WebhookUrlPolicy` | Tenant contexts blocked from reading platform-global (`TenantId == null`) delivery logs; `.IgnoreQueryFilters()` jobs preserved |
| `Plugins` | `PluginsDbContext` + `ExchangePluginTokenCommandHandler` + `PluginTokenValidationGuard` | Active installation + tenant match + `ITenantInfoResolver` active/non-suspended/non-deleted check at token issuance; `/plugin-api/*` confinement |
| `Finance` | `FinanceDbContext` + `FinanceOperationalScopeGuard` + `FinanceAnalyticsController` dual permissions | `[PermissionRequired("finance.receivables.view")]` + `[PermissionRequired("finance.payments.view")]` -> multi-resource FLS union |
| `Media` | `MediaDbContext` + `DownloadService` dual-root confinement + `DownloadService.PublicSessions` | Strict `FileHost/` + `wwwroot/uploads/` canonical path guard; SHA-256 public session cache deduplication |
| `OrganizationCore` | `OrganizationCoreDbContext` + `SiteOperationalScopeOwnershipVerifier` | Verified `Site` tenant ownership & coordinates for Identity operational scope grants |
| `Venue` | `VenueDbContext` + `VenueOperationalScopeOwnershipVerifier` + `IOperationalScopeAccessResolver` | Verified `Facility` & `SchedulableResource` tenant ownership & coordinates for Identity operational scope grants |
| `CustomFields` | `CustomFieldsDbContext` + `CustomFieldsUserDataProvider`/`Anonymizer`/`Restrictor` | `Guid? tenantId`-scoped DSR export/anonymization/restriction + `FieldProjectionFileResponseGuardTests` |
| `DataTransfer` | `DataTransferDbContext` + `EfCoreEntityDataExchangeProviderBase.ApplyStrictTenantScope` | Fail-closed tenant scope across count, preload, lookup, and streaming export + FLS cell redaction |
| `CRM`, `Hrms`, `Communication`, `Analytics`, `CatalogPricing`, `Marketplace`, `PartyKernel`, `Football`, `WorkManagement` | `BaseDbContext` tenant filters + `FieldProjectionMiddleware` multi-resource FLS + `CachingBehavior` tenant/op-scope isolation + `IAutoRegisteredJob` explicit tenant loops | Covered uniformly by shared Core persistence, FLS union, cache isolation, and fail-closed `FallbackPolicy` (`1c01a2843`) |

---

## 5. JSENTINEL Scanner Reconciliation (Area F — Assigned Endpoints & Findings)

| JSENTINEL Ref | Endpoint / Surface | Classification | Resolution / Commit |
|---|---|---|---|
| `EP05`, `EP10`, `EP18`, `EP19`, `F18` | Public branding/discovery & pre-auth tenant lookup | Confirmed Hardening Applied | `ResolveTenantByDomainQueryHandler` (`IsVerified && IsActive && !IsDeleted`, Dev-only `*.localhost`, `StatusReason` scrubbed), `CustomizationController` `"public-discovery"` RL (`9fffee765`), `FallbackPolicy` (`1c01a2843`) |
| `EP40`, `EP41`, `F38`, `F41`, `F44` | Dynamic CORS & credentialed origin reflection | Confirmed Hardening Applied | `DynamicVerifiedCorsPolicyProvider` preserves `basePolicy.SupportsCredentials` and serves strictly verified/active cached origins (`9fffee765`) |
| `EP50`–`EP55`, `EP62`, `F48` | Custom domain management, DNS verify, redirects, downloads | Confirmed Hardening Applied | Exact TXT ownership (`DnsVerificationService`), ASCII RFC 1123 FQDN (`TenantDomain`), reserved/IdP denylist, same-tenant active `RedirectTo`, dual-root `DownloadService` + SHA-256 public session dedup (`9fffee765`) |
| `PB07`–`PB09`, `PB11` | Cross-tenant/platform boundary & privacy probes | Confirmed Hardening Applied | Compliance DSR (`b446a5575`), Integrations/FLS/Entitlements/DataExchange (`a3dc6f086`), Membership/OperationalScope/SignalR/Cache/Plugins (Slice T4) |
