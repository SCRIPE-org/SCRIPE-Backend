# Webhook System — Complete Technical Documentation

> **Version**: 2.0 — February 2026
> **Scope**: Full-stack webhook infrastructure (Backend C# + Frontend React 19 + TanStack Router)
> **Author**: SCRIPE Platform Team

---

## Table of Contents

1. [Overview](#overview)
2. [Scope Architecture](#scope-architecture)
3. [Architecture](#architecture)
4. [Backend — Domain Layer](#backend--domain-layer)
5. [Backend — Application Layer](#backend--application-layer)
6. [Backend — Infrastructure Layer](#backend--infrastructure-layer)
7. [Backend — API Endpoints](#backend--api-endpoints)
8. [Security — HMAC-SHA256 Signing](#security--hmac-sha256-signing)
9. [Retry & Circuit Breaker](#retry--circuit-breaker)
10. [Event Catalog](#event-catalog)
11. [Frontend — Module Structure](#frontend--module-structure)
12. [Frontend — Data Layer](#frontend--data-layer)
13. [Frontend — Presentation Layer](#frontend--presentation-layer)
14. [Payload Format](#payload-format)
15. [Verifying Webhook Signatures](#verifying-webhook-signatures)
16. [Secret Rotation](#secret-rotation)
17. [Database Schema](#database-schema)
18. [DI Wiring](#di-wiring)
19. [Dispatching Events from Code](#dispatching-events-from-code)
20. [Configuration Reference](#configuration-reference)
21. [Adding New Event Types](#adding-new-event-types)
22. [Troubleshooting](#troubleshooting)

---

## Overview

The SCRIPE Webhook System allows tenants and platform administrators to subscribe external endpoints to internal platform events. When an event occurs (e.g., `admin.created`, `tenant.suspended`, `email.failed`), SCRIPE delivers a signed HTTP POST to every active subscriber matching that event type **and** scope.

### Key Features

| Feature | Description |
|---------|-------------|
| **3-Level Scoping** | System (all events), Tenant (single tenant), Hierarchy (tenant + children) |
| **HMAC-SHA256 Signing** | Every payload is signed with `X-Webhook-Signature` (Stripe-style) |
| **Exponential Backoff Retry** | Up to N retries with delays: 0s → 5s → 30s → 5min |
| **Auto-Disable (Circuit Breaker)** | After N consecutive failures, subscription is automatically disabled |
| **Secret Rotation** | 24-hour grace period — both old and new secrets are valid during rotation |
| **Delivery Logs** | Full audit trail: request headers, payload, response body, latency, status |
| **Test Ping** | Send a `webhook.test` event to verify connectivity before going live |
| **Multi-Tenant Scoped** | Subscriptions can target system-wide, single tenant, or tenant hierarchy |
| **Admin UI** | Full CRUD + detail view + delivery log viewer with RTL support |
| **Encrypted IDs** | All exposed IDs are encrypted with `IIdEncryptionService` |

---

## Scope Architecture

The webhook system supports a **3-level scoping model** that controls which events a subscription receives:

### Scope Model

| Scope | TenantId | IncludeChildren | Receives Events From |
|-------|----------|-----------------|----------------------|
| **System** | `null` | — | All events from all tenants globally |
| **Tenant** | `{guid}` | `false` | Only events from that specific tenant |
| **Hierarchy** | `{guid}` | `true` | Events from the tenant + all descendant tenants |

### Who Creates What

| User Role | Can Create | TenantId Resolution |
|-----------|-----------|---------------------|
| **Super Admin** | System, Tenant, Hierarchy | `TenantId = null` (System scope) |
| **Tenant Admin** | Tenant, Hierarchy | `TenantId` auto-injected from JWT claims |

### Dispatch Matching Algorithm

When `DispatchAsync("event.type", payload, tenantId)` is called, the service performs a **two-pass filter**:

```
Pass 1 — Quick Filter:
  ┌─────────────────────────────────────────────────────────┐
  │ For each active subscription matching the event type:    │
  │                                                         │
  │   sub.TenantId == null?  → ✅ Match (System scope)       │
  │   No tenantId on event?  → ❌ Skip (only System match)   │
  │   sub.TenantId == eventTenantId?  → ✅ Match              │
  │   sub.IncludeChildren?  → 🔄 Allow through (verify P2)  │
  │   Otherwise → ❌ Skip                                     │
  └─────────────────────────────────────────────────────────┘

Pass 2 — Hierarchy Verification:
  ┌─────────────────────────────────────────────────────────┐
  │ For IncludeChildren subs where TenantId ≠ eventTenantId: │
  │                                                         │
  │   IsDescendantTenantAsync(sub.TenantId, eventTenantId)  │
  │     → Uses HierarchyPath string matching                │
  │     → ✅ if eventTenant is a child → Keep                │
  │     → ❌ if not a descendant → Remove                    │
  └─────────────────────────────────────────────────────────┘
```

### Scope in the API

The scope is represented as a string in API responses:

```json
{
  "scope": "System",        // TenantId is null
  "scope": "Tenant",        // TenantId is set, IncludeChildren = false
  "scope": "Hierarchy",     // TenantId is set, IncludeChildren = true
  "tenantName": "Acme Corp", // Resolved tenant name (null for System)
  "includeChildren": true
}
```

### Frontend Scope Badge

The UI renders scope as a colored badge:

| Scope | Color | Label |
|-------|-------|-------|
| System | Blue | `System` |
| Hierarchy | Purple | `Hierarchy` |
| Tenant | Gray | `Tenant` |

---

## Architecture

```
┌─────────────────────────────────────────────────────────────────────┐
│                         SCRIPE Backend                              │
│                                                                     │
│  ┌──────────────────┐    ┌──────────────────┐    ┌───────────────┐ │
│  │  Command Handler  │    │  IWebhookService  │    │ HttpClient    │ │
│  │  (e.g. CreateAdmin)│──>│  DispatchAsync()  │──>│ POST to URL   │ │
│  └──────────────────┘    └──────────────────┘    └───────┬───────┘ │
│                                   │                       │         │
│                                   ▼                       ▼         │
│                          ┌──────────────┐       ┌───────────────┐  │
│                          │ IWebhookRepo  │       │ External      │  │
│                          │ GetActiveBySub│       │ Endpoint      │  │
│                          │ AddDeliveryLog│       │ (client URL)  │  │
│                          └──────────────┘       └───────────────┘  │
└─────────────────────────────────────────────────────────────────────┘

                              Data Flow:

    1. An action occurs (e.g., admin.created)
    2. Handler calls IWebhookService.DispatchAsync("admin.created", payload, tenantId)
    3. Service queries IWebhookRepository for active subscribers matching the event
    4. Service applies scope matching (System → always, Tenant → exact, Hierarchy → descendant check)
    5. For each matching subscriber, a fire-and-forget background task is spawned
    6. Each task: signs payload with HMAC → POSTs to URL → logs result
    7. On failure: retries with exponential backoff
    8. After MaxConsecutiveFailures: subscription auto-disabled
```

### Clean Architecture Layers

```
Core.Domain/
├── Entities/
│   ├── WebhookSubscription.cs    ← Entity (scoped, with scope logic)
│   └── WebhookDeliveryLog.cs     ← Immutable audit log
├── Enums/
│   └── WebhookEnums.cs           ← WebhookDeliveryStatus enum
└── Abstractions/
    └── IWebhookRepository.cs     ← Repository contract + IsDescendantTenantAsync

Core.Application/
├── Abstractions/
│   └── IWebhookService.cs        ← Service interface + WebhookTestResult
├── DTOs/
│   └── WebhookDTOs.cs            ← 10 DTOs (with Scope, TenantName, IncludeChildren)
└── Features/Webhooks/
    ├── Commands/
    │   ├── WebhookCommands.cs     ← 6 command records
    │   └── WebhookCommandHandlers.cs ← 6 handlers (with GetScope + MapToResponse)
    └── Queries/
        ├── WebhookQueries.cs      ← 4 query records
        └── WebhookQueryHandlers.cs ← 4 handlers + EventCatalog

Core.Infrastructure/
└── Services/
    └── WebhookService.cs          ← Delivery engine (HMAC, retry, backoff, scope matching)

Host/API/Controllers/
└── WebhooksController.cs          ← 10 REST endpoints (with IncludeChildren)

Identity.Infrastructure/
└── Repositories/
    └── WebhookRepository.cs       ← EF Core implementation + IsDescendantTenantAsync
```

---

## Backend — Domain Layer

### WebhookSubscription Entity

**File**: `Core.Domain/Entities/WebhookSubscription.cs`
**Base**: `AuditableEntity<Guid>` (provides `Id`, `IsActive`, `CreatedAt`, `ModifiedAt`)

| Property | Type | Description |
|----------|------|-------------|
| `TenantId` | `Guid?` | Owning tenant. **Null = System scope** (receives events from ALL tenants) |
| `IncludeChildren` | `bool` | When `true` and `TenantId` is set, events from child tenants in the hierarchy are also delivered. Ignored for System scope |
| `IsSystemScope` | `bool` (computed) | `TenantId is null` — convenience property |
| `Url` | `string` (max 2048) | Target endpoint. Must be HTTPS in production |
| `Description` | `string?` (max 500) | Human-readable label |
| `Events` | `string[]` | JSON array of event types, e.g. `["admin.created", "tenant.updated"]` |
| `Secret` | `string` (max 128) | Current HMAC-SHA256 signing key (64-char hex) |
| `PreviousSecret` | `string?` (max 128) | Old secret kept during rotation grace period |
| `PreviousSecretExpiresAt` | `DateTime?` | When the old secret expires (24h after rotation) |
| `MaxRetries` | `int` (default: 3) | Max retry attempts per delivery |
| `ConsecutiveFailures` | `int` | Rolling count of consecutive failures (resets on success) |
| `MaxConsecutiveFailures` | `int` (default: 10) | Threshold to auto-disable |
| `LastDeliveryAt` | `DateTime?` | Timestamp of most recent delivery attempt |
| `LastDeliveryStatus` | `string?` (max 200) | e.g. `"200 OK"`, `"HTTP 500"`, `"Timeout"`, `"Auto-disabled"` |
| `TotalDeliveries` | `long` | Lifetime delivery attempts |
| `SuccessfulDeliveries` | `long` | Total HTTP 2xx deliveries |
| `FailedDeliveries` | `long` | Total non-2xx deliveries |

### WebhookDeliveryLog Entity

**File**: `Core.Domain/Entities/WebhookDeliveryLog.cs`

Immutable audit record for a single delivery attempt. Each retry creates a new log entry.

| Property | Type | Description |
|----------|------|-------------|
| `Id` | `Guid` | Also sent as `X-Webhook-Delivery` header for idempotency |
| `SubscriptionId` | `Guid` | FK → `WebhookSubscription` |
| `EventType` | `string` (max 200) | e.g. `"admin.created"` |
| `PayloadJson` | `string` | The JSON payload that was sent |
| `RequestUrl` | `string` (max 2048) | The URL the request was sent to |
| `RequestHeaders` | `string?` | JSON of sent headers (excluding secret) |
| `HttpStatusCode` | `int` | Response status code. `0` = network error / timeout |
| `ResponseBody` | `string?` (max 2048) | First 2KB of response body (truncated) |
| `ErrorMessage` | `string?` (max 2000) | Exception message on network failure |
| `AttemptNumber` | `int` | 1 = first try, 2+ = retries |
| `LatencyMs` | `double` | Round-trip time in milliseconds |
| `IsSuccess` | `bool` | `true` if HTTP 2xx |
| `CreatedAt` | `DateTime` | When this attempt was made |

### WebhookDeliveryStatus Enum

**File**: `Core.Domain/Enums/WebhookEnums.cs`

| Value | Int | Description |
|-------|-----|-------------|
| `Pending` | 0 | Delivery is queued / in-flight |
| `Success` | 1 | Delivered successfully (HTTP 2xx) |
| `Failed` | 2 | Failed after all retry attempts |
| `Disabled` | 3 | Subscription was auto-disabled — delivery skipped |

### IWebhookRepository Interface

**File**: `Core.Domain/Abstractions/IWebhookRepository.cs`

```csharp
public interface IWebhookRepository
{
    // ─── Subscriptions ─────────────────────────
    Task<WebhookSubscription?> GetByIdAsync(Guid id, CancellationToken ct);
    Task<List<WebhookSubscription>> GetActiveByEventAsync(string eventType, CancellationToken ct);
    Task<(IReadOnlyList<WebhookSubscription> Items, int Total)> GetPagedAsync(
        int page, int pageSize,
        string? search = null,
        bool? isActive = null,
        Guid? scopeTenantId = null,        // null = Super Admin sees all
        CancellationToken ct = default);
    Task AddAsync(WebhookSubscription subscription, CancellationToken ct);
    Task UpdateAsync(WebhookSubscription subscription, CancellationToken ct);
    Task DeleteAsync(WebhookSubscription subscription, CancellationToken ct);

    // ─── Delivery Logs ─────────────────────────
    Task AddDeliveryLogAsync(WebhookDeliveryLog log, CancellationToken ct);
    Task<(IReadOnlyList<WebhookDeliveryLog> Items, int Total)> GetDeliveryLogsAsync(
        Guid subscriptionId, int page, int pageSize, bool? isSuccess, CancellationToken ct);

    // ─── Statistics ────────────────────────────
    Task<Dictionary<string, object>> GetDeliveryStatsAsync(Guid subscriptionId, CancellationToken ct);

    // ─── Hierarchy ─────────────────────────────
    /// <summary>
    /// Check if eventTenantId is a descendant of parentTenantId
    /// in the tenant hierarchy using HierarchyPath.
    /// Used by the dispatch service for Hierarchy-scoped subscriptions.
    /// </summary>
    Task<bool> IsDescendantTenantAsync(
        Guid parentTenantId, Guid eventTenantId, CancellationToken ct);
}
```

---

## Backend — Application Layer

### IWebhookService Interface

**File**: `Core.Application/Abstractions/IWebhookService.cs`

```csharp
public interface IWebhookService
{
    /// <summary>
    /// Dispatch event to all matching subscribers (fire-and-forget background tasks).
    /// Applies scope filtering: System → always, Tenant → exact match, Hierarchy → descendant check.
    /// </summary>
    Task DispatchAsync(string eventType, object payload, Guid? tenantId = null, CancellationToken ct = default);

    /// <summary>
    /// Send a synchronous test ping. Returns result immediately for UI feedback.
    /// </summary>
    Task<WebhookTestResult> TestAsync(Guid subscriptionId, CancellationToken ct = default);
}

public sealed record WebhookTestResult(
    bool IsSuccess,
    int StatusCode,
    double LatencyMs,
    string? ResponsePreview,
    string? ErrorMessage
);
```

### DTOs

**File**: `Core.Application/DTOs/WebhookDTOs.cs`

#### Response DTOs

| DTO | Purpose | Key Scope Fields |
|-----|---------|------------------|
| `WebhookSubscriptionResponse` | Full detail (23 fields) — for detail page | `Scope`, `TenantId`, `TenantName`, `IncludeChildren` |
| `WebhookSubscriptionListItem` | Slim (14 fields) — for table view | `Scope`, `TenantName`, `IncludeChildren` |
| `WebhookSubscriptionListResponse` | Paginated list wrapper (`Items`, `TotalCount`, `Page`, `PageSize`) | — |
| `WebhookDeliveryLogResponse` | Single delivery log (12 fields) | — |
| `WebhookDeliveryLogListResponse` | Paginated delivery log wrapper | — |
| `WebhookDeliveryStatsResponse` | Aggregate stats (`TotalDeliveries`, `Successful`, `Failed`, `SuccessRate`, `AvgLatencyMs`, `ConsecutiveFailures`) | — |
| `WebhookEventTypeItem` | Event catalog entry (`Key`, `Category`, `Description`) | — |

#### WebhookSubscriptionResponse (Full Detail)

```csharp
public sealed record WebhookSubscriptionResponse(
    string Id,
    string Scope,              // "System", "Tenant", or "Hierarchy"
    string? TenantId,          // Encrypted tenant ID (null for System)
    string? TenantName,        // Resolved tenant display name
    bool IncludeChildren,      // Hierarchy flag
    string Url,
    string? Description,
    string[] Events,
    bool IsActive,
    string Secret,
    bool HasPreviousSecret,
    DateTime? PreviousSecretExpiresAt,
    int MaxRetries,
    int ConsecutiveFailures,
    int MaxConsecutiveFailures,
    DateTime? LastDeliveryAt,
    string? LastDeliveryStatus,
    long TotalDeliveries,
    long SuccessfulDeliveries,
    long FailedDeliveries,
    double SuccessRate,
    DateTime CreatedAt,
    DateTime? ModifiedAt
);
```

#### Request DTOs

| DTO | Fields |
|-----|--------|
| `CreateWebhookRequest` | `Url`, `Description`, `Events`, `IncludeChildren` (default false), `MaxRetries` (default 3), `MaxConsecutiveFailures` (default 10) |
| `UpdateWebhookRequest` | `Url?`, `Description?`, `Events?`, `IncludeChildren?`, `MaxRetries?`, `MaxConsecutiveFailures?` |

### Commands (SCRIPE)

**File**: `Core.Application/Features/Webhooks/Commands/WebhookCommands.cs`

| Command | Returns | Description |
|---------|---------|-------------|
| `CreateWebhookSubscriptionCommand` | `WebhookSubscriptionResponse` | Creates subscription, auto-generates 64-char hex secret. TenantId injected from JWT (null for Super Admin = System scope). Accepts `IncludeChildren` for hierarchy mode. |
| `UpdateWebhookSubscriptionCommand` | — | Updates URL, description, events, retry settings, `IncludeChildren` |
| `DeleteWebhookSubscriptionCommand` | — | Hard-deletes subscription + cascades delivery logs |
| `ToggleWebhookSubscriptionCommand` | — | Flips `IsActive` and resets `ConsecutiveFailures` on re-enable |
| `RotateWebhookSecretCommand` | `WebhookSubscriptionResponse` | Generates new secret, moves current to `PreviousSecret` with 24h expiry |
| `TestWebhookSubscriptionCommand` | `WebhookTestResult` | Sends synchronous `webhook.test` ping, returns result immediately |

#### Scope Resolution in Create Handler

```csharp
// In CreateWebhookSubscriptionCommandHandler:
private static string GetScope(WebhookSubscription sub) =>
    sub.TenantId is null ? "System"
    : sub.IncludeChildren ? "Hierarchy"
    : "Tenant";

// TenantId is set from the current user's JWT claims:
// - Super Admin: TenantId = null → System scope
// - Tenant Admin: TenantId = currentUser.TenantId → Tenant or Hierarchy scope
```

### Queries (SCRIPE)

**File**: `Core.Application/Features/Webhooks/Queries/WebhookQueries.cs`

| Query | Returns | Description |
|-------|---------|-------------|
| `GetWebhookSubscriptionsQuery` | `WebhookSubscriptionListResponse` | Paginated list with search + status filter. Uses `ICurrentUser` to determine scope visibility (Super Admin sees all, Tenant Admin sees own + system) |
| `GetWebhookSubscriptionByIdQuery` | `WebhookSubscriptionResponse` | Single subscription detail |
| `GetWebhookDeliveryLogsQuery` | `WebhookDeliveryLogListResponse` | Paginated delivery logs for a subscription |
| `GetAvailableWebhookEventsQuery` | `IReadOnlyList<WebhookEventTypeItem>` | Returns the static event catalog |

---

## Backend — Infrastructure Layer

### WebhookService Implementation

**File**: `Core.Infrastructure/Services/WebhookService.cs`

The delivery engine implements `IWebhookService` with the following architecture:

#### DispatchAsync Flow

```
DispatchAsync("admin.created", { id: "...", name: "..." }, tenantId)
    │
    ├── 1. Create scoped DI container (IServiceScopeFactory)
    ├── 2. Query IWebhookRepository.GetActiveByEventAsync("admin.created")
    ├── 3. Pass 1: Quick scope filtering
    │       ├── System (TenantId=null) → always match
    │       ├── Exact tenant match → match
    │       └── IncludeChildren → allow through for Pass 2
    ├── 4. Pass 2: Hierarchy verification (IsDescendantTenantAsync)
    │       └── Check if event's tenantId is a descendant of subscription's TenantId
    ├── 5. Serialize payload to JSON (camelCase)
    └── 6. For each matching subscriber:
            └── Task.Run(() => DeliverWithRetryAsync(sub.Id, eventType, json))
                                    │
                                    ├── Attempt 1: immediate
                                    ├── Attempt 2: wait 5s
                                    ├── Attempt 3: wait 30s
                                    └── Attempt 4: wait 5min
                                            │
                                            ├── On success: reset ConsecutiveFailures → 0
                                            └── On all failed: ConsecutiveFailures++
                                                └── If >= MaxConsecutiveFailures → auto-disable
```

#### DeliverSingleAsync — HTTP POST

For each attempt, the service:

1. **Generates a unique delivery ID** (`Guid.NewGuid()`)
2. **Creates HMAC-SHA256 signature**: `sha256=HMAC("{timestamp}.{payload}")`
3. **Builds the HTTP request** with 6 custom headers
4. **Sends with 30s timeout** via `IHttpClientFactory` (named client: `"WebhookDelivery"`)
5. **Captures response** (body truncated to 2KB)
6. **Returns a `WebhookDeliveryLog`** with full audit data

#### IsDescendantTenantAsync

The hierarchy check delegates to `IWebhookRepository.IsDescendantTenantAsync()`, which uses the tenant's `HierarchyPath` (a dot-separated path string like `/root/parent/child/`) to determine parent-child relationships without requiring cross-module dependencies.

#### Scoped DI for Background Tasks

The service uses `IServiceScopeFactory` to create scoped `DbContext` instances for background delivery tasks, since the parent HTTP request scope may already be disposed by the time the fire-and-forget task executes.

### WebhookRepository Implementation

**File**: `Identity.Infrastructure/Repositories/WebhookRepository.cs`

Standard EF Core implementation:
- `GetActiveByEventAsync`: Filters `IsActive == true` and uses `Events.Contains(eventType)`
- `GetPagedAsync`: Supports search on `Url` and `Description`, filter on `IsActive`, and **scope filtering** via `scopeTenantId` (null = Super Admin sees all, Guid = tenant sees own + system-scoped)
- `IsDescendantTenantAsync`: Checks if `eventTenantId`'s `HierarchyPath` contains `parentTenantId` using string matching
- Statistics queries use LINQ aggregation on `WebhookDeliveryLog`

---

## Backend — API Endpoints

**File**: `Host/API/Controllers/WebhooksController.cs`

Base route: `/api/v1/webhooks`

| Method | Route | Permission | Description |
|--------|-------|-----------|-------------|
| `GET` | `/` | `webhooks.view` | Paginated list (`?page=1&pageSize=20&search=&isActive=`) |
| `GET` | `/{id}` | `webhooks.view` | Single subscription detail |
| `GET` | `/{id}/logs` | `webhooks.view` | Delivery logs (`?page=1&pageSize=20&isSuccess=`) |
| `GET` | `/events` | `webhooks.view` | Available event catalog |
| `POST` | `/` | `webhooks.create` | Create subscription (accepts `IncludeChildren`) |
| `PUT` | `/{id}` | `webhooks.update` | Update subscription (accepts `IncludeChildren`) |
| `DELETE` | `/{id}` | `webhooks.delete` | Delete subscription + all logs |
| `PATCH` | `/{id}/toggle` | `webhooks.update` | Toggle active/inactive (resets failures on re-enable) |
| `POST` | `/{id}/rotate-secret` | `webhooks.update` | Rotate HMAC secret (24h grace) |
| `POST` | `/{id}/test` | `webhooks.update` | Send test ping |

### Controller Attributes

```csharp
[ApiController]
[ApiVersion("1.0")]
[Route("api/v{version:apiVersion}/[controller]")]
[AdminOnly]                      // Requires admin JWT
[BelongsToModule("Identity")]    // Module routing for micro mode
```

### Create Request Example

```json
POST /api/v1/webhooks
{
    "url": "https://example.com/webhook",
    "description": "My Production Webhook",
    "events": ["admin.created", "tenant.updated"],
    "includeChildren": true,
    "maxRetries": 3,
    "maxConsecutiveFailures": 10
}
```

### Response Example

```json
{
    "id": "oMmspLxz6V_RjRT...",
    "scope": "Hierarchy",
    "tenantId": "xJ3kL9m...",
    "tenantName": "Acme Corp",
    "includeChildren": true,
    "url": "https://example.com/webhook",
    "description": "My Production Webhook",
    "events": ["admin.created", "tenant.updated"],
    "isActive": true,
    "secret": "a1b2c3d4e5f6...",
    "hasPreviousSecret": false,
    "previousSecretExpiresAt": null,
    "maxRetries": 3,
    "consecutiveFailures": 0,
    "maxConsecutiveFailures": 10,
    "lastDeliveryAt": null,
    "lastDeliveryStatus": null,
    "totalDeliveries": 0,
    "successfulDeliveries": 0,
    "failedDeliveries": 0,
    "successRate": 0,
    "createdAt": "2026-02-18T08:30:00Z",
    "modifiedAt": null
}
```

---

## Security — HMAC-SHA256 Signing

Every webhook delivery is signed using the **Stripe signing pattern**:

### Signature Construction

```
1. timestamp = Unix epoch seconds (UTC)
2. signatureInput = "{timestamp}.{payloadJson}"
3. hmac = HMAC-SHA256(secret, signatureInput)
4. header = "sha256={hex(hmac)}"
```

### Request Headers

| Header | Value | Purpose |
|--------|-------|---------| 
| `X-Webhook-Signature` | `sha256=abc123...` | HMAC-SHA256 signature for verification |
| `X-Webhook-Timestamp` | `1708234567` | Unix timestamp (for replay attack prevention) |
| `X-Webhook-Event` | `admin.created` | Event type string |
| `X-Webhook-Delivery` | `{guid}` | Unique delivery ID (for idempotency) |
| `X-Webhook-Id` | `{guid}` | Subscription ID |
| `User-Agent` | `SCRIPE-Webhook/1.0` | Identifies the sender |
| `Content-Type` | `application/json` | Payload format |

### Why This Pattern?

- **Authenticity**: Only someone with the secret can produce a valid signature
- **Integrity**: Any modification to the payload invalidates the signature
- **Replay protection**: Timestamp prevents replaying old payloads (receivers should reject timestamps > 5 min old)
- **Idempotency**: `X-Webhook-Delivery` lets receivers deduplicate retried deliveries

---

## Retry & Circuit Breaker

### Retry Strategy

| Attempt | Delay | Total Elapsed |
|---------|-------|---------------|
| 1 | Immediate | 0s |
| 2 | 5 seconds | 5s |
| 3 | 30 seconds | 35s |
| 4 | 5 minutes | 5m 35s |

Configuration per subscription:
- `MaxRetries`: How many retries after the initial attempt (default: 3, so 4 total attempts)
- Before each retry, the service re-checks if the subscription is still active

### Circuit Breaker (Auto-Disable)

```
                    ┌───────────────────────────────────┐
                    │       All attempts failed          │
                    │   ConsecutiveFailures++            │
                    └───────────────┬───────────────────┘
                                    │
                    ┌───────────────▼───────────────────┐
                    │   ConsecutiveFailures >=           │
                    │   MaxConsecutiveFailures?          │
                    └──────┬──────────────┬─────────────┘
                           │              │
                     YES   ▼        NO    ▼
              ┌─────────────────┐  ┌──────────────┐
              │ IsActive = false │  │ Continue     │
              │ Status = "Auto-  │  │ monitoring   │
              │ disabled"        │  │              │
              └─────────────────┘  └──────────────┘
```

- **Default threshold**: 10 consecutive failures
- **Reset on success**: Any successful delivery resets `ConsecutiveFailures` to 0
- **Manual re-enable**: Admins can toggle the subscription back to active via the UI or API

---

## Event Catalog

All available webhook events, defined in `WebhookQueryHandlers.cs`:

### Admin Events

| Key | Category | Description |
|-----|----------|-------------|
| `admin.created` | Admin | New admin account created |
| `admin.updated` | Admin | Admin profile or status changed |
| `admin.deleted` | Admin | Admin soft-deleted |
| `admin.blocked` | Admin | Admin account blocked |
| `admin.unblocked` | Admin | Admin account unblocked |

### Role Events

| Key | Category | Description |
|-----|----------|-------------|
| `role.created` | Role | New role created |
| `role.updated` | Role | Role permissions or name changed |
| `role.deleted` | Role | Role soft-deleted |

### Tenant Events

| Key | Category | Description |
|-----|----------|-------------|
| `tenant.created` | Tenant | New tenant provisioned |
| `tenant.updated` | Tenant | Tenant settings changed |
| `tenant.suspended` | Tenant | Tenant suspended |

### User Events

| Key | Category | Description |
|-----|----------|-------------|
| `user.created` | User | New user registered |
| `user.updated` | User | User profile changed |
| `user.deleted` | User | User soft-deleted |

### Communication Events

| Key | Category | Description |
|-----|----------|-------------|
| `notification.sent` | Notification | Notification dispatched |
| `email.sent` | Email | Email successfully delivered |
| `email.failed` | Email | Email permanently failed |

### Security Events

| Key | Category | Description |
|-----|----------|-------------|
| `security.login_failed` | Security | Failed login attempt |
| `security.account_locked` | Security | Account locked after max attempts |
| `security.2fa_enabled` | Security | Two-factor authentication enabled |

### System Events

| Key | Category | Description |
|-----|----------|-------------|
| `audit.action` | Audit | Any auditable action occurred |
| `webhook.test` | Webhook | Test ping dispatched |

---

## Frontend — Module Structure

The frontend webhook module follows SCRIPE's clean architecture pattern:

```
src/modules/system/webhooks/
├── di.ts                            # Module DI container
├── index.ts                         # Public exports
└── src/
    ├── domain/
    │   ├── entities/
    │   │   ├── Webhook.ts           # Entity classes with getters + scope logic
    │   │   └── WebhookRequests.ts   # Request payload types
    │   └── interfaces/
    │       ├── IWebhookRepository.ts # Repository contract
    │       └── IWebhookService.ts    # Service contract
    │
    ├── data/
    │   ├── models/
    │   │   └── WebhookModel.ts      # API JSON shapes (raw types)
    │   ├── mappers/
    │   │   └── WebhookMapper.ts     # JSON → Entity transformations (incl. scope fields)
    │   ├── services/
    │   │   └── WebhookService.ts    # HTTP client (API calls)
    │   └── repositories/
    │       └── WebhookRepository.ts # IWebhookRepository implementation
    │
    └── presentation/
        ├── viewmodels/
        │   ├── useWebhooksViewModel.ts      # List page orchestrator (scope badge column)
        │   ├── useWebhookFormViewModel.ts    # Create/Edit form logic (IncludeChildren)
        │   └── useWebhookDetailViewModel.ts  # Detail page orchestrator
        ├── views/
        │   ├── WebhooksView.tsx             # List page (GenericCrudView + scope column)
        │   └── WebhookDetailView.tsx        # Detail page with tabs
        └── components/
            ├── WebhookForm.tsx              # Create/Edit dialog with event picker + IncludeChildren
            ├── WebhookStatusBadge.tsx       # Active/Failing/Disabled badge
            ├── WebhookSecretPanel.tsx       # Secret display + rotation UI
            ├── WebhookStatsCards.tsx        # KPI cards (total, success, failed, rate)
            ├── DeliveryLogTable.tsx         # Delivery log viewer (Core UI Table, RTL-aware)
            └── TestPingButton.tsx           # Test ping with response preview
```

### Data Flow

```
API Response (JSON)
    │
    ▼
WebhookModel.ts  ──→  Raw JSON shapes (incl. scope, tenantName, includeChildren)
    │
    ▼
WebhookMapper.ts ──→  Transform JSON → Entity classes (maps scope fields)
    │
    ▼
Webhook.ts       ──→  Entity classes with getters + computed properties + scopeLabel
    │
    ▼
WebhookRepository.ts ──→ Maps API calls to domain return types
    │
    ▼
ViewModel hooks  ──→  Compose state, mutations, computed values
    │
    ▼
Views/Components ──→  Pure UI rendering (Core UI Table, RTL badges)
```

---

## Frontend — Data Layer

### Entity Classes

**`Webhook.ts`** — 4 entity classes:

| Class | Fields | Computed Properties |
|-------|--------|---------------------|
| `WebhookSubscription` | 23 fields (incl. `scope`, `tenantId`, `tenantName`, `includeChildren`) | `isAutoDisabled`, `displayName`, `eventCount`, `isRotatingSecret`, `scopeLabel` |
| `WebhookSubscriptionListItem` | 14 fields (incl. `scope`, `tenantName`, `includeChildren`) | `displayName`, `eventCount`, `isAutoDisabled`, `isHealthy`, `isWarning`, `isCritical`, `scopeLabel` |
| `WebhookDeliveryLog` | 12 fields | `statusText`, `isRetry`, `isNetworkError` |
| `WebhookEventType` | 3 fields | *(plain data)* |

### Models (API JSON Shapes)

**`WebhookModel.ts`** — TypeScript interfaces matching the API JSON:

```typescript
interface WebhookSubscriptionJson {
    id: string;
    scope: string;              // "System" | "Tenant" | "Hierarchy"
    tenantId: string | null;
    tenantName: string | null;
    includeChildren: boolean;
    url: string;
    description: string | null;
    events: string[];
    isActive: boolean;
    secret: string;
    // ... + 12 more fields
}

interface WebhookDeliveryLogJson { /* 12 fields */ }
interface WebhookEventTypeJson { key: string; category: string; description: string; }
```

### Mapper

**`WebhookMapper.ts`** — Transforms JSON → Entity (including scope fields):

```typescript
class WebhookMapper {
    static toSubscriptionEntity(json: WebhookSubscriptionJson): WebhookSubscription;
    static toListItemEntity(json: WebhookSubscriptionListItemJson): WebhookSubscriptionListItem;
    static toDeliveryLogEntity(json: WebhookDeliveryLogJson): WebhookDeliveryLog;
    static toEventTypeEntity(json: WebhookEventTypeJson): WebhookEventType;
}
```

### Service (HTTP Client)

**`WebhookService.ts`** — Raw API calls:

| Method | Endpoint | Returns |
|--------|----------|---------|
| `getSubscriptions(params)` | `GET /webhooks` | Paginated list |
| `getSubscription(id)` | `GET /webhooks/{id}` | Single subscription |
| `getDeliveryLogs(id, params)` | `GET /webhooks/{id}/logs` | Paginated logs |
| `getAvailableEvents()` | `GET /webhooks/events` | Event catalog |
| `createSubscription(data)` | `POST /webhooks` | Created subscription |
| `updateSubscription(id, data)` | `PUT /webhooks/{id}` | No content |
| `deleteSubscription(id)` | `DELETE /webhooks/{id}` | No content |
| `toggleSubscription(id)` | `PATCH /webhooks/{id}/toggle` | No content |
| `rotateSecret(id)` | `POST /webhooks/{id}/rotate-secret` | Updated subscription |
| `testSubscription(id)` | `POST /webhooks/{id}/test` | Test result |

### Repository

**`WebhookRepository.ts`** — Implements `IWebhookRepository`, maps service calls through the mapper.

---

## Frontend — Presentation Layer

### Views

#### WebhooksView (List Page)

- Uses `GenericCrudView` for the table with custom columns
- Custom `onCreateClick` handler opens `WebhookForm` dialog (bypasses GenericCrudView's built-in form)
- Columns: URL (with icon), Description, Events (badge count), **Scope** (colored badge), Status, Success Rate (progress bar), Last Delivery

#### WebhookDetailView (Detail Page)

- Tabbed layout: **Overview**, **Delivery Logs**
- `WebhookStatsCards`: KPI cards showing total/success/failed/rate
- `WebhookSecretPanel`: Shows masked secret with copy button + rotation UI
- `DeliveryLogTable`: Paginated delivery log table with filtering (success/failed), expandable rows showing Error, Request URL, Payload (JSON-formatted), and Response Body (scrollable with `max-h-60`)
- `TestPingButton`: Send test ping with a Popover showing status, HTTP code, latency, error messages, and scrollable response preview

### ViewModels

#### useWebhooksViewModel

- Orchestrator for the list page
- Provides CRUD config for `GenericCrudView`
- Handles toggle status action
- Defines table columns + row actions (view, toggle, delete)
- Includes **Scope badge column** (System=blue, Hierarchy=purple, Tenant=gray)

#### useWebhookFormViewModel

- Manages create/edit form state
- Fetches available events via `webhookRepository.getAvailableEvents()`
- Groups events by category for the accordion picker
- Tracks selected events + form validation
- **`IncludeChildren` checkbox** for hierarchy scope
- Handles create/edit mutations via TanStack Query

#### useWebhookDetailViewModel

- Fetches subscription detail + delivery logs
- Manages delivery stats
- Handles secret rotation, toggle, test ping, delete mutations

### Components

#### WebhookForm

- Used for both create and edit modes
- **Event Picker**: Accordion grouped by category with:
  - Category-level "select all" checkboxes
  - Individual event checkboxes with key + description
  - Badge showing selected/total per category
- **"Include Child Tenants" checkbox** — enables Hierarchy scope

#### WebhookStatusBadge

Renders a colored badge based on subscription health:

| State | Color | Logic |
|-------|-------|-------|
| Active | Green | `isActive && consecutiveFailures == 0` |
| Active (Failing) | Amber | `isActive && consecutiveFailures > 0` |
| Disabled | Red | `!isActive` |
| Auto-Disabled | Red (with icon) | `consecutiveFailures >= maxConsecutiveFailures` |

#### DeliveryLogTable

- Uses **Core UI `Table` component** (`<Table>`, `<TableHeader>`, `<TableBody>`, `<TableRow>`, `<TableHead>`, `<TableCell>`) for consistent styling and **automatic RTL/LTR support**
- Expandable rows with details: Error Message, Request URL, Payload (JSON-formatted), Response Body
- All expandable `<pre>` blocks use `whitespace-pre-wrap break-all overflow-y-auto max-h-60` for proper text wrapping and scrolling without horizontal overflow
- Status filter tabs: All / Success / Failed
- Pagination controls

#### TestPingButton

- Sends a synchronous test ping via popover
- Displays: Status icon, HTTP status code, latency, error message (if any), and response body preview
- Response preview uses scrollable `<pre>` with `max-h-60` and text wrapping

---

## Payload Format

Every webhook delivery sends a JSON payload:

```json
{
    "event": "admin.created",
    "timestamp": "2026-02-18T01:30:00Z",
    "data": {
        "id": "550e8400-e29b-41d4-a716-446655440000",
        "name": "John Doe",
        "email": "john@example.com",
        "role": "Admin"
    }
}
```

The `data` field contains the serialized event payload (varies per event type).

---

## Verifying Webhook Signatures

### Node.js Example

```javascript
const crypto = require('crypto');

function verifyWebhookSignature(payload, signature, timestamp, secret) {
    // 1. Reject stale timestamps (> 5 minutes old)
    const currentTime = Math.floor(Date.now() / 1000);
    if (Math.abs(currentTime - parseInt(timestamp)) > 300) {
        throw new Error('Timestamp too old — possible replay attack');
    }

    // 2. Compute expected signature
    const signatureInput = `${timestamp}.${payload}`;
    const expectedSig = 'sha256=' + crypto
        .createHmac('sha256', secret)
        .update(signatureInput)
        .digest('hex');

    // 3. Constant-time comparison
    if (!crypto.timingSafeEqual(
        Buffer.from(signature),
        Buffer.from(expectedSig)
    )) {
        throw new Error('Invalid signature');
    }

    return JSON.parse(payload);
}

// Express.js middleware
app.post('/webhook', express.raw({ type: 'application/json' }), (req, res) => {
    try {
        const event = verifyWebhookSignature(
            req.body.toString(),
            req.headers['x-webhook-signature'],
            req.headers['x-webhook-timestamp'],
            process.env.WEBHOOK_SECRET
        );
        console.log('Verified event:', event);
        res.status(200).send('OK');
    } catch (err) {
        res.status(401).send(err.message);
    }
});
```

### Python Example

```python
import hmac
import hashlib
import time
import json

def verify_webhook(payload: bytes, signature: str, timestamp: str, secret: str) -> dict:
    # 1. Reject stale timestamps
    current_time = int(time.time())
    if abs(current_time - int(timestamp)) > 300:
        raise ValueError("Timestamp too old")

    # 2. Compute expected signature
    sig_input = f"{timestamp}.{payload.decode()}"
    expected = "sha256=" + hmac.new(
        secret.encode(), sig_input.encode(), hashlib.sha256
    ).hexdigest()

    # 3. Constant-time comparison
    if not hmac.compare_digest(signature, expected):
        raise ValueError("Invalid signature")

    return json.loads(payload)
```

### C# Example

```csharp
using System.Security.Cryptography;
using System.Text;

public static bool VerifyWebhookSignature(
    string payload, string signature, string timestamp, string secret)
{
    var signatureInput = $"{timestamp}.{payload}";
    using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
    var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(signatureInput));
    var expected = $"sha256={Convert.ToHexString(hash).ToLowerInvariant()}";

    return CryptographicOperations.FixedTimeEquals(
        Encoding.UTF8.GetBytes(signature),
        Encoding.UTF8.GetBytes(expected)
    );
}
```

---

## Secret Rotation

The rotation flow provides zero-downtime secret changes:

```
1. Admin triggers "Rotate Secret" via UI or POST /webhooks/{id}/rotate-secret
2. Backend generates a new 64-char hex secret
3. Current secret → PreviousSecret (with 24h expiry)
4. New secret → Secret
5. For 24 hours, receivers can verify with EITHER secret
6. After 24 hours, PreviousSecret expires and is cleared
```

**Best practice**: After rotating, update your receiving endpoint to use the new secret. The 24-hour grace period gives you time without missing any events.

---

## Database Schema

### WebhookSubscriptions Table

```sql
CREATE TABLE "WebhookSubscriptions" (
    "Id"                       RAW(16)         PRIMARY KEY,
    "TenantId"                 RAW(16),                     -- NULLABLE: null = System scope
    "IncludeChildren"          NUMBER(1)       DEFAULT 0,   -- Hierarchy flag
    "Url"                      NVARCHAR2(2048) NOT NULL,
    "Description"              NVARCHAR2(500),
    "Events"                   NCLOB           NOT NULL,    -- JSON array
    "Secret"                   NVARCHAR2(128)  NOT NULL,
    "PreviousSecret"           NVARCHAR2(128),
    "PreviousSecretExpiresAt"  TIMESTAMP,
    "MaxRetries"               NUMBER(10)      DEFAULT 3,
    "ConsecutiveFailures"      NUMBER(10)      DEFAULT 0,
    "MaxConsecutiveFailures"   NUMBER(10)      DEFAULT 10,
    "LastDeliveryAt"           TIMESTAMP,
    "LastDeliveryStatus"       NVARCHAR2(200),
    "TotalDeliveries"          NUMBER(19)      DEFAULT 0,
    "SuccessfulDeliveries"     NUMBER(19)      DEFAULT 0,
    "FailedDeliveries"         NUMBER(19)      DEFAULT 0,
    "IsActive"                 NUMBER(1)       DEFAULT 1,
    "CreatedAt"                TIMESTAMP       NOT NULL,
    "ModifiedAt"               TIMESTAMP,
    "CreatedBy"                NVARCHAR2(450),
    "ModifiedBy"               NVARCHAR2(450)
);
```

### WebhookDeliveryLogs Table

```sql
CREATE TABLE "WebhookDeliveryLogs" (
    "Id"               RAW(16)         PRIMARY KEY,
    "SubscriptionId"   RAW(16)         NOT NULL REFERENCES "WebhookSubscriptions"("Id") ON DELETE CASCADE,
    "EventType"        NVARCHAR2(200)  NOT NULL,
    "PayloadJson"      NCLOB           NOT NULL,
    "RequestUrl"       NVARCHAR2(2048) NOT NULL,
    "RequestHeaders"   NCLOB,
    "HttpStatusCode"   NUMBER(10)      DEFAULT 0,
    "ResponseBody"     NVARCHAR2(2048),
    "ErrorMessage"     NVARCHAR2(2000),
    "AttemptNumber"    NUMBER(10)      DEFAULT 1,
    "LatencyMs"        FLOAT           DEFAULT 0,
    "IsSuccess"        NUMBER(1)       DEFAULT 0,
    "CreatedAt"        TIMESTAMP       NOT NULL
);

CREATE INDEX "IX_WebhookDeliveryLogs_SubscriptionId"
    ON "WebhookDeliveryLogs" ("SubscriptionId");
```

---

## DI Wiring

| Registration | Location |
|-------------|----------|
| `IWebhookService → WebhookService` | `Core.Infrastructure/DependencyInjection.cs` |
| `IWebhookRepository → WebhookRepository` | `Identity.Infrastructure/DependencyInjection.cs` |
| `DbSet<WebhookSubscription>` | `IdentityDbContext` |
| `DbSet<WebhookDeliveryLog>` | `IdentityDbContext` |
| `HttpClient "WebhookDelivery"` | `Program.cs` via `builder.Services.AddHttpClient("WebhookDelivery")` |

---

## Dispatching Events from Code

To fire a webhook event from any handler or service:

```csharp
public class CreateAdminCommandHandler : IRequestHandler<CreateAdminCommand, Result<AdminResponse>>
{
    private readonly IWebhookService _webhooks;

    public async Task<Result<AdminResponse>> Handle(CreateAdminCommand request, CancellationToken ct)
    {
        // ... create admin logic ...

        // Fire webhook event (non-blocking, fire-and-forget)
        // tenantId enables scope matching:
        //   - System webhooks always receive this
        //   - Tenant webhooks receive this only if their TenantId matches
        //   - Hierarchy webhooks receive this if admin.TenantId is a descendant
        await _webhooks.DispatchAsync(
            "admin.created",
            new { id = admin.Id, name = admin.FullName, email = admin.Email },
            tenantId: admin.TenantId,
            ct
        );

        return Result<AdminResponse>.Success(response);
    }
}
```

The dispatch is non-blocking — it fans out to background tasks immediately.

---

## Configuration Reference

### Backend Settings

```json
// appsettings.json — no webhook-specific settings required.
// The system uses sensible defaults:
// - MaxRetries: 3 (per subscription, configurable via API)
// - MaxConsecutiveFailures: 10 (per subscription, configurable via API)
// - HTTP timeout: 30 seconds (hardcoded in WebhookService)
// - Retry delays: 0s, 5s, 30s, 5min (hardcoded in WebhookService)
// - Secret length: 64-char hex (auto-generated)
// - Secret rotation grace period: 24 hours
// - Response body capture: truncated to 2KB
```

### Frontend API Endpoints

```typescript
// Defined in src/core/config/api-endpoints.ts
const WEBHOOK_ENDPOINTS = {
    LIST:           '/api/v1/webhooks',
    DETAIL:         '/api/v1/webhooks/:id',
    LOGS:           '/api/v1/webhooks/:id/logs',      // ⚠️ /logs not /deliveries
    EVENTS:         '/api/v1/webhooks/events',
    CREATE:         '/api/v1/webhooks',
    UPDATE:         '/api/v1/webhooks/:id',
    DELETE:         '/api/v1/webhooks/:id',
    TOGGLE:         '/api/v1/webhooks/:id/toggle',
    ROTATE_SECRET:  '/api/v1/webhooks/:id/rotate-secret',
    TEST:           '/api/v1/webhooks/:id/test',
};
```

### Permissions

| Permission Code | Required For |
|----------------|-------------|
| `webhooks.view` | List, Detail, Logs, Event Catalog |
| `webhooks.create` | Create subscription |
| `webhooks.update` | Update, Toggle, Rotate Secret, Test |
| `webhooks.delete` | Delete subscription |

---

## Adding New Event Types

To add a new webhook event to the system:

### 1. Register the event in the catalog

**File**: `Core.Application/Features/Webhooks/Queries/WebhookQueryHandlers.cs`

```csharp
private static readonly IReadOnlyList<WebhookEventTypeItem> EventCatalog =
[
    // ... existing events ...
    new("invoice.created", "Invoice", "New invoice generated"),
    new("invoice.paid", "Invoice", "Invoice payment received"),
];
```

### 2. Dispatch from the handler

```csharp
await _webhookService.DispatchAsync(
    "invoice.created",
    new { id = invoice.Id, amount = invoice.Total, currency = "USD" },
    tenantId: invoice.TenantId,   // Enables scope matching
    ct
);
```

That's it — no other configuration needed. Active subscribers for `invoice.created` will automatically receive deliveries based on their scope.

---

## Troubleshooting

### "No events showing in the event picker"

**Cause**: GenericCrudView's built-in form was rendering with `options: []` instead of the custom WebhookForm dialog.

**Fix**: Ensure `onCreateClick` is set in the `CrudConfig` to open the custom dialog:
```typescript
config.onCreateClick = () => setCreateDialogOpen(true);
```

### "Auto-disabled" subscription

The subscription exceeded `MaxConsecutiveFailures` (default: 10) consecutive failed deliveries.

**Fix**:
1. Verify the target URL is accessible
2. Check delivery logs for error details
3. Toggle the subscription back to active via the UI or API

### "Invalid signature" on receiver side

**Check**:
1. Are you using the correct (current) secret?
2. Are you constructing the signature input as `{timestamp}.{rawBody}` (not parsed JSON)?
3. Are you using the raw request body bytes (not a re-serialized version)?
4. Is the secret still in its grace period? Try both current and previous secrets.

### Delivery log shows "Request timed out (30s)"

The target endpoint took longer than 30 seconds to respond.

**Fix**: Optimize the receiver endpoint to respond immediately (return 200 OK), then process the event asynchronously.

### Webhook not firing for an event

**Check**:
1. Is the subscription active? (`isActive === true`)
2. Does the subscription have the event type in its `events` array?
3. Is `IWebhookService.DispatchAsync()` being called in the handler for that event?
4. Is the event's `tenantId` compatible with the subscription's scope? (System = all, Tenant = exact match, Hierarchy = descendant check)
5. Check backend logs for `"No active webhook subscribers for event {EventType}"`

### Frontend delivery logs returning 404

**Cause**: The frontend was calling `/webhooks/{id}/deliveries` but the backend endpoint is `/webhooks/{id}/logs`.

**Fix**: Ensure `API_ENDPOINTS.WEBHOOKS.DELIVERY_LOGS` is defined as:
```typescript
DELIVERY_LOGS: (id: string) => `${V1}/webhooks/${id}/logs`
```

### Scope not showing in the list table

**Cause**: The `WebhookSubscriptionListItem` DTO was missing `Scope`, `TenantName`, and `IncludeChildren` fields.

**Fix**: Ensure the backend's `MapToResponse` includes the `GetScope()` helper and all scope-related fields are returned in both list and detail responses.
