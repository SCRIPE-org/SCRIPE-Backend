# 📘 Technical Reference & Architecture Guide

> **Deep Dive into Security, Multi-Tenancy, and RBAC Architecture**
> _Last Updated: 2026-01-31_

This document provides a detailed technical breakdown of the implemented features, covering security mechanisms, multi-tenancy logic, and architectural patterns.

---

## 🏗️ 1. Multi-Tenancy Architecture

The system implements a **Hierarchical Multi-Tenancy** model using a single shared database (Discriminator-based).

### 1.1 Tenant Hierarchy

- **Structure**: Tenants are organized in a tree structure using `HierarchyPath` (Materialized Path pattern).
- **Paths**: e.g., `root/sub-tenant/department/`.
- **Querying**: `StartsWith()` is used to fetch sub-trees efficiently.
- **Entity**: `Identity.Domain.Entities.Tenant` (Code, Name, ParentId, HierarchyPath).

### 1.2 Data Isolation (`IDataScopeService`)

- **Scope**: Every request is scoped to the current user's Tenant.
- **Enforcement**:
  - `DataScopeService` calculates accessible `TenantIds` based on the user's role and hierarchy.
  - **Repositories**: Manually apply `.Where(t => validIds.Contains(t.Id))` in critical queries.
  - **Registration**: Users can be registered into specific tenants via `TenantId` payload.

### 1.3 Tenant Validation

- **Command**: `CreateTenantCommand`
- **Validators**:
  - `Code`: Must be unique within the parent scope (or globally if enforced).
  - `HierarchyDepth`: Limited to prevent recursion attacks.

---

## 🛡️ 2. Security Architecture

### 2.1 Authentication & Tokens

- **JWT**: Stateless authentication.
- **Refresh Tokens**: Stored in database (`RefreshToken` entity), rotating, revokable.
- **ID Encryption**: `IdEncryptionService` obscures integer/GUID IDs in API responses (AES).

### 2.2 Two-Factor Authentication (2FA)

- **Mechanism**: TOTP (Time-Based One-Time Password) / Email OTP / Phone OTP.
- **Entities**: `User.IsTwoFactorEnabled`, `User.TwoFactorSecret`.
- **Flow**:
  1. `POST /2fa/enable` -> Returns QR Code.
  2. `POST /2fa/confirm` -> Verifies code & Activates.
  3. `POST /login` -> Returns `2fa_required` if enabled.
  4. `POST /2fa/verify` -> Exchanges 2FA code for Access Token.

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
  - **No Fallback**: Unknown schemes throw explicit Security Exception.
  - **Renaming**: Files are renamed to `Guid.NewGuid()` to prevent directory traversal.

### 2.6 Concurrency Control

- **Entity**: `OtpCode`
- **Mechanism**: `[Timestamp] byte[] RowVersion`.
- **Defense**: Prevents "Double Spending" of OTP codes by throwing `DbUpdateConcurrencyException`.

---

## 🔐 3. RBAC & Permissions

### 3.1 Dynamic Permissions

- **Storage**: `Permission` entity.
- **Assignment**: `RolePermission` (Many-to-Many).
- **Caching**: Permissions are cached per user in `Redis` / `MemoryCache` for performance.

### 3.2 Authorization Attributes

- `[AdminOnly]`: Requires standard Admin JWT.
- `[UserOnly]`: Requires Client User JWT.
- `[PermissionRequired("users.create")]`: granular check.

### 3.3 Field-Level Security

- **Middleware**: `FieldProjectionMiddleware`.
- **Logic**:
  - Checks `RestrictedFields` property on the User's Role.
  - **Action**: Strips sensitive JSON fields (e.g., `salary`, `phoneNumber`) from the response _before_ it leaves the server.

---

## 🌍 4. Localization (i18n)

- **Infrastructure**: `Microsoft.Extensions.Localization`.
- **Resources**:
  - `src/Core/Core.Application/Resources/SharedResources.en.resx`
  - `src/Core/Core.Application/Resources/SharedResources.ar.resx`
- **Usage**: Inject `IStringLocalizer<SharedResources>` and access via `_localizer["Key"]`.
- **Header**: `Accept-Language: ar-SA`.

---

## 📡 5. API Standards & Swagger

### 5.1 Error Responses

- **Format**: Standardized `ErrorResponse` DTO.

```json
{
  "statusCode": 400,
  "message": "Validation Failed",
  "errors": ["Email is required"]
}
```

- **Swagger**: All endpoints documented with `[ProducesResponseType(typeof(ErrorResponse), ...)]`.

### 5.2 Examples

- **XML Comments**: DTOs contain `<example>` tags to populate Swagger UI with realistic data (including Encrypted ID simulation).

---

## 🛠️ Developer Guide

### Adding a New Feature

1. **Define Entity**: In `Core.Domain` or `Modules/X/Domain`.
2. **Migration**: `dotnet ef migrations add Name`.
3. **CQRS**: Create `Command`, `CommandHandler`, `Validator`.
4. **Endpoint**: Add Controller with `[ProducesResponseType]`.
5. **Localization**: Add keys to `.resx`.

### Running Tests

- **Background**: `dotnet build` ensures strict code quality rules.
