# Entitlements Module — Architecture Reference

> **Last updated**: 2026-03-06  
> **Status**: Production-ready (Phases 1-4 complete)  
> **Total endpoints**: 19 across 4 controllers

---

## Table of Contents

1. [Overview](#overview)
2. [Entity Model](#entity-model)
3. [Resolution Chain](#resolution-chain)
4. [API Endpoints](#api-endpoints)
5. [Context-Aware Frontend Scoping](#context-aware-frontend-scoping)
6. [Feature Catalog](#feature-catalog)
7. [Default Editions](#default-editions)
8. [Permission Auto-Population](#permission-auto-population)
9. [Background Jobs](#background-jobs)
10. [Cross-Module Integration](#cross-module-integration)
11. [Caching Strategy](#caching-strategy)
12. [Permissions](#permissions)
13. [File Map](#file-map)

---

## 1. Overview

The Entitlements module implements **edition-based SaaS feature gating** for the SCRIPE platform.
It controls *what* each tenant can do based on their subscribed Edition (plan).

```
┌─────────────────────────────────────────────────────────────────┐
│                    ENTITLEMENTS MODULE                          │
│                                                                 │
│   Edition ──── EditionFeature ──── Feature (catalog)           │
│      │                                                          │
│      └──── TenantSubscription ──── Tenant (Identity)           │
│                                                                 │
│   TenantFeatureOverride ──── Feature                           │
│   (per-tenant custom deals)                                    │
│                                                                 │
│   Resolution: Override → Edition → Default                     │
│   Enforcement: FeatureCheckBehavior (AstraFlow pipeline)         │
│   + TenantQuotaService (dual-source)                           │
└─────────────────────────────────────────────────────────────────┘
```

### Key Properties

| Property | Value |
|----------|-------|
| Module isolation | Fully isolated; Identity never references Entitlements |
| Backward compatible | When Entitlements is not deployed, NoOpFeatureChecker returns unlimited/enabled for all |
| Cache strategy | Singleton FeatureCache, per-tenant lazy-load, manual invalidation on mutation |
| Merge rules | Multi-subscription: Boolean=OR (true wins), Numeric=MAX, String=first wins |

---

## 2. Entity Model

### Feature
Global catalog of all gatable features across all modules.

| Field | Type | Description |
|-------|------|-------------|
| `Id` | Guid | PK |
| `Name` | string(200) | Unique key, e.g. `Identity.MaxAdminsPerTenant` |
| `ValueType` | enum | `Boolean`, `Numeric`, `String` |
| `DefaultValue` | string(500) | Fallback when no edition/override configured |
| `Module` | string(100) | Owning module name |
| `Description` | string(500) | Human-readable description |
| `IsSystem` | bool | If true, cannot be deleted via API |

### Edition
A subscription plan (e.g., "Free", "Standard", "Enterprise").

| Field | Type | Description |
|-------|------|-------------|
| `Id` | Guid | PK |
| `Name` | string(200) | Unique plan name |
| `DisplayNameEn` | string(300) | English display label |
| `DisplayNameAr` | string(300) | Arabic display label |
| `Description` | string(1000) | Plan description |
| `IsSystem` | bool | Cannot be deleted |
| `IsRetired` | bool | Hidden from new assignments |
| `CreatedByTenantId` | Guid? | If set, this is a retail edition |

### EditionFeature
Junction: maps a Feature value to an Edition.

| Field | Type | Description |
|-------|------|-------------|
| `EditionId` | Guid | FK → Edition |
| `FeatureId` | Guid | FK → Feature |
| `Value` | string(500) | Edition-specific value |

### TenantSubscription
Links a tenant to an Edition.

| Field | Type | Description |
|-------|------|-------------|
| `TenantId` | Guid | FK → Tenant (Identity) |
| `EditionId` | Guid | FK → Edition |
| `Type` | enum | `Base`, `Trial`, `AddOn` |
| `Status` | enum | `Active`, `Canceled`, `Trialing`, `Expired` |
| `StartDate` | DateTime | When subscription started |
| `EndDate` | DateTime? | When subscription ended (null = indefinite) |
| `TrialEndsAt` | DateTime? | Trial expiry date |
| `GracePeriodEndsAt` | DateTime? | Grace period after trial/payment failure |

### TenantFeatureOverride
Per-tenant custom value override (e.g., enterprise deal: "give this tenant 500 admins").

| Field | Type | Description |
|-------|------|-------------|
| `TenantId` | Guid | FK → Tenant (Identity) |
| `FeatureId` | Guid | FK → Feature |
| `Value` | string(500) | Override value |
| `Reason` | string(500) | Optional justification |

---

## 3. Resolution Chain

When resolving a feature value for a tenant, the system checks three sources in order:

```
Priority 1: TenantFeatureOverride  → found? return it
Priority 2: EditionFeature          → found? return it (merged from all active subscriptions)
Priority 3: Feature.DefaultValue    → return it (global fallback)
```

### Multi-Subscription Merge Rules

When a tenant has multiple active subscriptions (e.g., Base + AddOn):

| ValueType | Merge Rule | Example |
|-----------|-----------|---------|
| Boolean | OR — `true` wins | If Base=false, AddOn=true → `true` |
| Numeric | MAX — highest wins, -1 (unlimited) beats all | Base=50, AddOn=100 → `100` |
| String | First subscription wins (Base > Trial > AddOn) | — |

### The `-1` Convention

For numeric features, `-1` means **unlimited** (no limit enforced). When `GetLimitAsync` returns `-1`, quota checks are skipped entirely.

---

## 4. API Endpoints

### Features Controller (`/api/v1/features`) — 5 endpoints

| Method | Endpoint | Permission |
|--------|----------|------------|
| GET | `/api/v1/features?page=&pageSize=&search=` | `features.view` |
| GET | `/api/v1/features/{id}` | `features.view` |
| POST | `/api/v1/features` | `features.create` |
| PUT | `/api/v1/features/{id}` | `features.update` |
| DELETE | `/api/v1/features/{id}` | `features.delete` |

### Editions Controller (`/api/v1/editions`) — 6 endpoints

| Method | Endpoint | Permission |
|--------|----------|------------|
| GET | `/api/v1/editions?page=&pageSize=&search=&includeRetired=` | `editions.view` |
| GET | `/api/v1/editions/{id}` | `editions.view` |
| POST | `/api/v1/editions` | `editions.create` |
| PUT | `/api/v1/editions/{id}` | `editions.update` |
| PUT | `/api/v1/editions/{editionId}/features/{featureId}` | `editions.update` |
| DELETE | `/api/v1/editions/{id}` | `editions.delete` |

### Subscriptions Controller — 5 endpoints

| Method | Endpoint | Permission |
|--------|----------|------------|
| POST | `/api/v1/tenants/{tenantId}/subscription` | `editions.assign` |
| PUT | `/api/v1/tenants/{tenantId}/subscription` | `editions.assign` |
| DELETE | `/api/v1/subscriptions/{id}` | `editions.assign` |
| GET | `/api/v1/tenants/{tenantId}/subscriptions` | `editions.view` |
| GET | `/api/v1/subscriptions/{id}` | `editions.view` |

### Tenant Features Controller — 4 endpoints

| Method | Endpoint | Permission |
|--------|----------|------------|
| GET | `/api/v1/tenants/{tenantId}/features/overrides` | `features.view` |
| GET | `/api/v1/tenants/{tenantId}/features/resolved` | `features.view` |
| PUT | `/api/v1/tenants/{tenantId}/features/{featureId}` | `features.override` |
| DELETE | `/api/v1/tenants/{tenantId}/features/{featureId}` | `features.override` |

---

## 5. Context-Aware Frontend Scoping

The frontend ViewModels detect user context and call different backend endpoints accordingly.
All scoping is **backend-driven** — the frontend only chooses which endpoint to call.

### Detection Pattern

```typescript
const userTenantId = useAppStore(s => s.user?.tenantId);       // null for system admin
const { currentTenant, isInTenantWorld } = useTenantContext(); // drill-down state
const isSystemCatalogMode = !userTenantId && !isInTenantWorld;
const effectiveTenantId = isInTenantWorld ? currentTenant?.id : userTenantId;
```

### Scoping per Module

| Module | System Admin (no drill-down) | Tenant Admin | Drill-Down |
|--------|------------------------------|--------------|------------|
| **Features** | `GET /features` (full catalog, CRUD) | `GET /features/effective` (effective features, read-only) | `GET /features/effective` (tenant's effective) |
| **Editions** | `GET /editions` (all editions, CRUD) | `GET /editions` (system + own retail, scoped by backend) | `GET /editions` (drilled-down tenant's editions only) |
| **Permissions** | `GET /permissions` (full catalog, read-only) | `GET /tenants/{id}/permissions` (tenant's assigned permissions) | `GET /tenants/{id}/permissions` (drilled-down tenant's) |

### Edition Drill-Down Scoping

The `GetEditionsQueryHandler` uses `X-Tenant-Context` header to scope:
- **No tenant context**: Returns all editions (system + retail from all tenants)
- **With tenant context**: Returns only system editions + retail editions created by that tenant (`excludeSystemEditions = visibleToTenantId.HasValue`)

### Permission Scoping

Permissions use the `TenantPermission` join table to track which permissions are assigned to each tenant.
The `GetTenantPermissionsQueryHandler` returns only permissions from that table for the given tenant ID.

---

## 6. Feature Catalog (Seeded)

14 features seeded on startup via `FeatureSeeder`:

| Name | Type | Default | Module |
|------|------|---------|--------|
| `Identity.MaxAdminsPerTenant` | Numeric | -1 | Identity |
| `Identity.MaxRolesPerTenant` | Numeric | -1 | Identity |
| `Identity.MaxUserGroupsPerTenant` | Numeric | -1 | Identity |
| `Identity.MaxDirectChildren` | Numeric | -1 | Identity |
| `Identity.TwoFactorEnabled` | Boolean | true | Identity |
| `Identity.ExternalAuthEnabled` | Boolean | true | Identity |
| `Communication.Enabled` | Boolean | true | Communication |
| `Communication.Webhooks` | Boolean | true | Communication |
| `Communication.EmailTemplates` | Boolean | true | Communication |
| `Communication.MaxWebhooksPerTenant` | Numeric | -1 | Communication |
| `Media.Enabled` | Boolean | true | Media |
| `Media.MaxStorageMB` | Numeric | -1 | Media |
| `Media.MaxFileUploadMB` | Numeric | 25 | Media |
| `Tenancy.AuditRetentionDays` | Numeric | 90 | Tenancy |

---

## 7. Default Editions (Seeded)

`EditionSeeder` creates two system editions if none exist:

### Free Edition

| Feature | Value |
|---------|-------|
| MaxAdminsPerTenant | 5 |
| MaxRolesPerTenant | 3 |
| MaxUserGroupsPerTenant | 1 |
| MaxDirectChildren | 0 (no sub-tenants) |
| TwoFactorEnabled | false |
| ExternalAuthEnabled | false |
| Communication.Enabled | true |
| Communication.Webhooks | false |
| Communication.EmailTemplates | false |
| MaxWebhooksPerTenant | 0 |
| Media.Enabled | true |
| MaxStorageMB | 256 |
| MaxFileUploadMB | 10 |
| AuditRetentionDays | 30 |

### Standard Edition

| Feature | Value |
|---------|-------|
| MaxAdminsPerTenant | 50 |
| MaxRolesPerTenant | 10 |
| MaxUserGroupsPerTenant | 5 |
| MaxDirectChildren | 5 |
| TwoFactorEnabled | true |
| ExternalAuthEnabled | true |
| Communication.Enabled | true |
| Communication.Webhooks | true |
| Communication.EmailTemplates | true |
| MaxWebhooksPerTenant | 10 |
| Media.Enabled | true |
| MaxStorageMB | 5120 (5 GB) |
| MaxFileUploadMB | 25 |
| AuditRetentionDays | 90 |

---

## 8. Permission Auto-Population

When a tenant is assigned an edition (or changes edition), the system automatically syncs their permission pool:

```
AssignEdition/ChangeEdition → extract enabled modules →
  for each Boolean feature ending with ".Enabled" where value == "true" →
    extract module name (e.g. "Communication" from "Communication.Enabled") →
    SyncPermissionsForModulesAsync:
      1. Get all permission IDs for enabled modules (via RequiredModule field)
      2. Get currently assigned permission IDs for tenant
      3. Add missing, remove excess from disabled modules
      4. Preserve manually-assigned permissions (no RequiredModule)
```

### Architecture (Cross-Module via Core Interfaces)

```
┌─────────────────────┐        ┌──────────────────────┐
│   Entitlements       │        │    Identity           │
│                      │        │                       │
│   AssignEdition      │───────▶│   ITenantPermission   │
│   Handler           │  calls  │   Manager             │
│                      │        │                       │
│   ExtractEnabled    │        │   IPermissionReader   │
│   Modules()         │        │                       │
└─────────────────────┘        └──────────────────────┘
          │                              │
          └────── via Core.Application ──┘
              (IPermissionReader, ITenantPermissionManager)
```

### Merge Strategy

- **Additive**: Adds permissions for newly-enabled modules
- **Removes**: Removes permissions from disabled modules only
- **Preserves**: Manually-assigned permissions (RequiredModule = null) are never touched
- **Resurrection**: Soft-deleted permissions are resurrected instead of duplicated

---

## 9. Background Jobs

### Trial Reconciliation (`TrialReconciliationJob`)

| Property | Value |
|----------|-------|
| Schedule | Daily at 2:00 AM UTC |
| Job ID | `entitlements-trial-reconciliation` |

**Logic:**
1. Find subscriptions with `Status == Trialing` and `TrialEndsAt < now`
2. If `GracePeriodEndsAt > now` → leave in grace period (features remain active)
3. If `GracePeriodEndsAt <= now` or not set → set `Status = Expired`, invalidate feature cache
4. Also checks for expired grace periods on any active subscriptions

### Soft-Delete Cleanup (`EntitlementsSoftDeleteCleanupJob`)

| Property | Value |
|----------|-------|
| Schedule | Daily at 3:00 AM UTC |
| Job ID | `entitlements-soft-delete-cleanup` |
| Retention | 30 days (configurable) |

---

## 10. Cross-Module Integration

### Boundary Rules (Inviolable)

| Rule | Description |
|------|-------------|
| Identity NEVER references Entitlements | Creates circular dependency |
| Entitlements NEVER writes to Identity tables directly | Uses Core interfaces |
| Tenant entity has NO EditionId field | TenantSubscription owns the mapping |
| Feature checks run as AstraFlow pipeline behavior | Not embedded in Identity handlers |

### Core Interfaces

| Interface | Defined In | Implemented By |
|-----------|-----------|---------------|
| `IFeatureChecker` | Core.Application | Entitlements (real) / Core (NoOp default) |
| `IPermissionReader` | Core.Application | Identity.Infrastructure |
| `ITenantPermissionManager` | Core.Application | Identity.Infrastructure |
| `IRequireFeature` | Core.Application | Commands that need feature gating |

### TenantQuotaService Dual-Source

```
FeatureChecker (Edition-based) → TenantSettings (legacy) → Unlimited (-1)
```

When Entitlements is deployed, quota limits come from the edition's features.
When not deployed, `NoOpFeatureChecker` returns -1, so `TenantSettings` is the effective source.

---

## 11. Caching Strategy

### FeatureCache (Singleton)

- **Scope**: Per-tenant dictionary of resolved feature values
- **Population**: Lazy-loaded on first `IsEnabledAsync`/`GetLimitAsync` call
- **Invalidation**: Manual — called by:
  - `InvalidateTenant(tenantId)` — subscription/override mutations
  - `InvalidateAll()` — edition/feature mutations
- **Commands**: Implement `IInvalidatesCache` to trigger invalidation via `CachingBehavior`

### Cache Flow

```
Request → FeatureCheckBehavior → FeatureChecker
  → cache hit? return value
  → cache miss? LoadAndCacheAllFeaturesAsync:
      1. Load all feature definitions (for defaults)
      2. Load tenant overrides
      3. Load active subscriptions + edition features
      4. Apply resolution chain + merge rules
      5. Cache entire resolved dictionary
      6. Return value
```

---

## 12. Permissions (Seeded)

| Permission | Resource | Action | Description |
|-----------|----------|--------|-------------|
| `features.view` | features | view | View feature catalog |
| `features.create` | features | create | Create new features |
| `features.update` | features | update | Update features |
| `features.delete` | features | delete | Delete features |
| `features.override` | features | override | Set/remove tenant overrides |
| `features.resolve` | features | resolve | View resolved feature values |
| `editions.view` | editions | view | View editions |
| `editions.create` | editions | create | Create editions |
| `editions.update` | editions | update | Update editions |
| `editions.delete` | editions | delete | Delete editions |
| `editions.assign` | editions | assign | Assign/change/revoke subscriptions |
| `editions.retire` | editions | retire | Retire editions |

---

## 13. File Map

```
src/Modules/Entitlements/
├── Entitlements.Domain/
│   ├── Entities/
│   │   ├── Feature.cs
│   │   ├── Edition.cs
│   │   ├── EditionFeature.cs
│   │   ├── FeatureValueType.cs
│   │   ├── TenantSubscription.cs
│   │   ├── TenantFeatureOverride.cs
│   │   ├── SubscriptionType.cs
│   │   └── SubscriptionStatus.cs
│   ├── Interfaces/
│   │   ├── IFeatureRepository.cs
│   │   ├── IEditionRepository.cs
│   │   ├── ISubscriptionRepository.cs
│   │   └── IFeatureOverrideRepository.cs
│   └── Specifications/
│       └── FeatureSearchSpec.cs
│
├── Entitlements.Application/
│   ├── Abstractions/
│   │   └── IFeatureCache.cs
│   ├── Commands/
│   │   ├── FeatureCommands.cs
│   │   ├── CreateFeatureCommandHandler.cs
│   │   ├── UpdateFeatureCommandHandler.cs
│   │   ├── DeleteFeatureCommandHandler.cs
│   │   ├── EditionCommands.cs
│   │   ├── EditionCommandHandlers.cs
│   │   ├── SubscriptionCommands.cs
│   │   ├── SubscriptionCommandHandlers.cs (+ permission auto-pop)
│   │   ├── OverrideCommands.cs
│   │   └── OverrideCommandHandlers.cs
│   ├── Queries/
│   │   ├── FeatureQueries.cs
│   │   ├── GetFeaturesQueryHandler.cs
│   │   ├── GetFeatureByIdQueryHandler.cs
│   │   ├── EditionQueries.cs
│   │   ├── EditionQueryHandlers.cs
│   │   ├── SubscriptionQueries.cs
│   │   ├── SubscriptionQueryHandlers.cs
│   │   ├── OverrideQueries.cs
│   │   └── OverrideQueryHandlers.cs
│   ├── DTOs/
│   │   ├── CreateFeatureRequest.cs
│   │   ├── UpdateFeatureRequest.cs
│   │   ├── FeatureListResponse.cs
│   │   ├── FeatureResponse.cs
│   │   ├── EditionDTOs.cs
│   │   ├── EditionRequests.cs
│   │   ├── SubscriptionDTOs.cs
│   │   ├── SubscriptionRequests.cs
│   │   ├── OverrideDTOs.cs
│   │   └── OverrideRequests.cs
│   ├── Services/
│   │   └── EditionConstraintValidator.cs
│   └── DependencyInjection.cs
│
└── Entitlements.Infrastructure/
    ├── BackgroundJobs/
    │   ├── EntitlementsSoftDeleteCleanupJob.cs
    │   └── TrialReconciliationJob.cs
    ├── Persistence/
    │   ├── EntitlementsDbContext.cs
    │   ├── Seeding/
    │   │   ├── FeatureSeeder.cs
    │   │   └── EditionSeeder.cs
    │   └── Repositories/
    │       ├── FeatureRepository.cs
    │       ├── EditionRepository.cs
    │       ├── SubscriptionRepository.cs
    │       └── FeatureOverrideRepository.cs
    ├── Services/
    │   ├── FeatureChecker.cs
    │   └── FeatureCache.cs
    ├── DependencyInjection.cs
    └── EntitlementsStartupSeeder.cs

src/Core/Core.Application/Abstractions/
├── IFeatureChecker.cs
├── IRequireFeature.cs
├── IPermissionReader.cs
└── ITenantPermissionManager.cs

src/Core/Core.Application/Behaviors/
└── FeatureCheckBehavior.cs

src/Host/API/Controllers/Entitlements/
├── FeaturesController.cs
├── EditionsController.cs
├── SubscriptionsController.cs
└── TenantFeaturesController.cs
```
