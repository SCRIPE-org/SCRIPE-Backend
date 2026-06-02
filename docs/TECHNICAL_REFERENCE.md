# 📘 Technical Reference & Architecture Guide

> **Deep Dive into Security, Multi-Tenancy, and RBAC Architecture**
> _Last Updated: 2026-02-14_

This document provides a detailed technical breakdown of the implemented features, covering security mechanisms, multi-tenancy logic, and architectural patterns.

---

## 🏗️ 1. Multi-Tenancy Architecture

The system implements a **Hierarchical Multi-Tenancy** model using a single shared database (Discriminator-based).

### 1.1 Tenant Hierarchy

- **Structure**: Tenants are organized in a tree structure using `HierarchyPath` (Materialized Path pattern).
- **Paths**: e.g., `/root-id/sub-tenant-id/department-id/`.
- **Querying**: `StartsWith()` is used to fetch sub-trees efficiently.
- **Entity**: `Identity.Domain.Entities.Tenant` (Code, Name, ParentId, HierarchyPath).

### 1.2 Data Isolation (`IDataScopeService`)

- **Scope**: Every request is scoped to the current user's Tenant.
- **Enforcement**:
  - `DataScopeService` calculates accessible `TenantIds` based on the user's role and hierarchy.
  - **Repositories**: Manually apply `.Where(t => validIds.Contains(t.Id))` in critical queries.
  - **Registration**: Users can be registered into specific tenants via `TenantId` payload.

### 1.3 Tenant Settings

Each tenant has configurable settings:

| Setting | Type | Description |
|---------|------|-------------|
| `Theme` | string | UI theme name |
| `PrimaryColor` | string | Hex color for branding |
| `LogoUrl` | string | Tenant logo path |
| `MaxAdmins` | int | Max admins allowed |
| `MaxUsers` | int | Max users allowed |
| `DefaultLanguage` | string | `ar` or `en` |
| `SessionTimeout` | int | Session timeout (minutes) |

### 1.4 Permission Pools

Each tenant has a **subset** of all system permissions. Child tenants can only have permissions their parent has. Removing a permission cascades to all children.

---

## 🛡️ 2. Security Architecture

### 2.1 Authentication & Tokens

- **JWT**: Lean tokens with identity claims only (ID, username, tenantId, hierarchyPath).
- **Refresh Tokens**: Stored in database (`RefreshToken` entity), rotating, revokable.
- **ID Encryption**: `IdEncryptionService` obscures integer/GUID IDs in API responses (AES-256-CBC).
- **Permission Cache**: Permissions resolved server-side from `IAdminPermissionCache` — NOT from JWT claims.

### 2.2 Two-Factor Authentication (2FA)

- **Mechanism**: TOTP (Time-Based One-Time Password) with authenticator apps.
- **Entities**: `Admin.IsTwoFactorEnabled`, `Admin.TwoFactorSecret`.
- **Backup Codes**: 10 bcrypt-hashed backup codes per admin.
- **Replay Prevention**: TOTP codes tracked for 60 seconds to prevent reuse.
- **Flow**:
  1. `POST /2fa/enable` → Returns QR Code + backup codes.
  2. `POST /2fa/confirm` → Verifies code & Activates.
  3. `POST /login` → Returns `requires2FA` if enabled.
  4. `POST /2fa/verify` → Exchanges 2FA code for Access Token.

### 2.3 Rate Limiting

- **Middleware**: ASP.NET Core Rate Limiting.
- **Policies**:
  - `Global`: 100 requests / minute (IP-based).
  - `Login`: 10 requests / 5 minutes (Prevent Brute Force).
  - `DDoS Protection`: Queue limit of 0 (Fail fast).

### 2.4 Global Exception Handling

- **Middleware**: `GlobalExceptionMiddleware`.
- **Behavior**:
  - **Development**: Returns full stack trace.
  - **Production**: Returns generic `ErrorResponse` (JSON).
  - **Standard format**: `{ "statusCode": 500, "message": "An internal error occurred" }`.

### 2.5 File Upload Security

- **Service**: `FileService`
- **Protection**:
  - **Strict Allowlist**: Only whitelisted extensions (`.jpg`, `.pdf`) allowed per scheme.
  - **Content-Type Validation**: MIME type must match extension.
  - **No Fallback**: Unknown schemes throw explicit Security Exception.
  - **Renaming**: Files are renamed to `Guid.NewGuid()` to prevent directory traversal.

### 2.6 Concurrency Control

- **Entity**: `OtpCode`
- **Mechanism**: `[Timestamp] byte[] RowVersion`.
- **Defense**: Prevents "Double Spending" of OTP codes by throwing `DbUpdateConcurrencyException`.

- **Entity**: `TenantSubscription` (E1)
- **Mechanism**: `[ConcurrencyCheck] Guid ConcurrencyStamp`.
- **Defense**: Prevents race conditions (e.g., concurrent cancel + reconciliation) by detecting mid-air collisions. Stamp refreshed on every write.

### 2.7 Account Lockout

- **Configurable via `SecurityOptions`**:
  - `MaxFailedAttempts`: 5 (default)
  - `LockoutMinutes`: 15 (default)
- Failed logins increment `FailedLoginAttempts` → auto-lockout after threshold.

---

## 🔐 3. RBAC & Permissions

### 3.1 Server-Side Permission Cache

Permissions are cached per admin at login time:

```csharp
IAdminPermissionCache.PrimeCache(
    adminId,
    roles: ["Admin", "Manager"],
    permissions: ["admins.view", "admins.create", ...],
    restrictedFields: { "admins": ["salary", "ssn"] },
    permissionScopes: { "admins.view": "Own" }
);
```

**Why server-side?** Immediate revocation — no waiting for JWT expiry.

### 3.2 Authorization Attributes

- `[AdminOnly]`: Requires standard Admin JWT.
- `[UserOnly]`: Requires Client User JWT.
- `[Authenticated]`: Either Admin or User.
- `[PermissionRequired("users.create")]`: Granular check against cache.

### 3.3 Field-Level Security

- **Storage**: `RolePermission.RestrictedFields` (JSON array).
- **Middleware**: `FieldProjectionMiddleware`.
- **Logic**: Strips sensitive JSON fields (e.g., `salary`, `phoneNumber`) from the response _before_ it leaves the server.

### 3.4 Data Scope

Each permission can be scoped:
- **`All`**: Access all records within the admin's tenant hierarchy.
- **`Own`**: Access only records created by or assigned to the admin.

### 3.5 Complete Permission Categories

| Category | Permissions |
|----------|------------|
| `admins` | `view`, `create`, `update`, `delete`, `assign_role`, `remove_role`, `impersonate`, `transfer` |
| `roles` | `view`, `create`, `update`, `delete`, `assign_permissions` |
| `permissions` | `view` |
| `tenants` | `view`, `create`, `update`, `delete`, `manage_permissions`, `cascade_delete` |
| `subscriptions` | `view`, `create`, `update`, `delete` |
| `editions` | `view`, `create`, `update`, `delete` |
| `promotions` | `view`, `create`, `update`, `delete` |
| `users` | `view`, `create`, `update`, `delete` |
| `menus` | `view`, `create`, `update`, `delete` |
| `audit` | `view`, `export` |
| `recycle_bin` | `view`, `restore` |
| `dashboard` | `view`, `export` |

---

## 💎 4. Entitlements & Subscription Management

### 4.1 Subscription Lifecycle

Full lifecycle management: Assign → Renew → Suspend → Resume → Cancel → Expire. Each state transition publishes domain events consumed by the Identity module for admin activation/deactivation.

### 4.2 Renewal — New Row Pattern (B2)

Renewals create a **new `TenantSubscription` row** (Stripe pattern). The old subscription is marked `Expired`. This preserves a complete revenue audit trail per billing cycle.

### 4.3 Promotion Expiry (A1)

`PromotionExpiresAt` tracks when time-limited promotions expire. Calculated from `DurationDays` at subscription time. On renewal, expired promos are stripped — not carried forward.

### 4.4 Cross-Module Integration (H1)

`Admin.DeactivationReason` tracks why an admin was deactivated (`Manual`, `SubscriptionSuspended`, `SubscriptionExpired`). Resume only reactivates admins deactivated by subscription — manually-deactivated admins stay off.

### 4.5 Input Validation (G1)

All 8 subscription commands validated via FluentValidation with localized error messages (`ILocalizer`). Business rules include: can't renew as Trial, can't convert to Trial, positive refund amounts, and string length limits.

See [Subscription Management](features/subscription-management.md) for full details.

---

## 🌍 5. Localization (i18n)

- **Infrastructure**: `Microsoft.Extensions.Localization`.
- **Resources**:
  - `src/Core/Core.Application/Resources/SharedResources.en.resx`
  - `src/Core/Core.Application/Resources/SharedResources.ar.resx`
- **Usage**: Inject `IStringLocalizer<SharedResources>` and access via `_localizer["Key"]`.
- **Header**: `Accept-Language: ar-SA`.

---

## 📋 6. Audit System

### 5.1 Four-Source Audit Pipeline

| Source | What It Captures |
|--------|-----------------|
| `AuditBehavior` (AstraFlow) | Every command: name, params, who, result |
| `AuditableEntityInterceptor` (EF Core) | Entity create/update/delete with old/new value diffs |
| `IAuditService` (Manual) | Login attempts, security events, custom events |
| `RequestLoggingMiddleware` | Every HTTP request: method, path, status, timing, IP |

### 5.2 AuditLog Entity

Key fields: `Timestamp`, `EventType`, `Action`, `EntityType`, `EntityId`, `AdminId`, `OldValues`, `NewValues`, `ChangedFields`, `IpAddress`, `UserAgent`.

### 5.3 Real-Time

`AuditHub` (SignalR) broadcasts new audit events for live dashboards.

---

## 📡 7. API Standards & Swagger

### 6.1 Error Responses

- **Format**: Standardized `ErrorResponse` DTO.

```json
{
  "statusCode": 400,
  "message": "Validation Failed",
  "errors": ["Email is required"]
}
```

- **Swagger**: All endpoints documented with `[ProducesResponseType(typeof(ErrorResponse), ...)]`.

### 6.2 Examples

- **XML Comments**: DTOs contain `<example>` tags to populate Swagger UI with realistic data (including Encrypted ID simulation).

---

## 🛠️ 8. Developer Guide

### Adding a New Feature

1. **Define Entity**: In `Core.Domain` or `Modules/X/Domain`.
2. **Migration**: `dotnet ef migrations add Name`.
3. **SCRIPE**: Create `Command`, `CommandHandler`, `Validator`.
4. **Endpoint**: Add Controller with `[ProducesResponseType]`.
5. **Permissions**: Add to `DatabaseSeeder.cs` permission seed.
6. **Localization**: Add keys to `.resx`.
7. **Audit**: Automatically covered by pipeline behaviors.

See [tutorials](tutorials/) for step-by-step guides.

---

## Related Docs

- [Architecture](architecture.md) — High-level overview
- [Authorization](authorization.md) — Full RBAC reference
- [Deep Analysis](deep-analysis.md) — Internal patterns & trade-offs
- [Features](features/) — Individual feature documentation
- [Subscription Management](features/subscription-management.md) — Full entitlements reference
