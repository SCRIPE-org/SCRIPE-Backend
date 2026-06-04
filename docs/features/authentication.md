# Authentication & Session Management

> Admin login, JWT tokens, refresh flow, logout, and session tracking.

---

## Overview

The authentication system handles admin login with username/password, issues JWT access tokens + refresh tokens, supports session tracking across devices, and integrates with the 2FA system. All authentication events are audit-logged.

---

## Architecture

```mermaid
sequenceDiagram
    participant Client
    participant Controller as AdminAuthController
    participant AstraFlow
    participant Handler as AdminLoginCommandHandler
    participant Repo as AdminRepository
    participant JWT as JwtService
    participant Cache as PermissionCache
    participant Audit as AuditService

    Client->>Controller: POST /api/auth/admin/login
    Controller->>AstraFlow: Send(AdminLoginCommand)
    AstraFlow->>Handler: Handle()
    Handler->>Repo: GetByUsernameAsync()
    Handler->>Handler: Verify password (bcrypt)
    Handler->>Handler: Check lockout status
    alt 2FA Enabled
        Handler-->>Client: { Requires2FA: true }
    else No 2FA
        Handler->>Cache: PrimeCache(permissions, roles)
        Handler->>JWT: GenerateAdminToken()
        Handler->>Repo: Create RefreshToken
        Handler->>Audit: LogLoginAttempt (success)
        Handler-->>Client: { accessToken, refreshToken, expiresAt }
    end
```

---

## API Endpoints

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/auth/admin/login` | ❌ | Admin login |
| `POST` | `/api/auth/admin/refresh` | ❌ | Refresh access token |
| `POST` | `/api/auth/admin/logout` | ✅ | Logout (revoke refresh token) |
| `GET` | `/api/auth/admin/me` | ✅ | Get current admin profile |
| `GET` | `/api/auth/admin/sessions` | ✅ | List active sessions |
| `DELETE` | `/api/auth/admin/sessions/{id}` | ✅ | Revoke specific session |
| `DELETE` | `/api/auth/admin/sessions` | ✅ | Revoke all other sessions |
| `GET` | `/api/auth/admin/security-log` | ✅ | Security activity log |

---

## Backend Implementation

### Login Flow

1. **Controller** receives `AdminLoginRequest` (username, password, deviceInfo)
2. **Handler** looks up admin by username via `IAdminRepository`
3. **Security checks**:
   - Account exists → `"Invalid username or password"` if not
   - Account is active → `"Account is deactivated"` if not
   - Not locked out → `"Account is locked until {date}"` if locked
4. **Password verification** via `IPasswordHasher.Verify()` (bcrypt)
   - On failure: increment `FailedLoginAttempts`
   - If `FailedLoginAttempts >= MaxFailedAttempts`: set `LockoutEnd` (lockout period configurable)
5. **2FA check**: If `IsTwoFactorEnabled`, return `{ Requires2FA: true }` — no tokens issued
6. **Token generation**:
   - Extract roles, permissions, restricted fields via `IAdminSecurityService`
   - Prime server-side `IAdminPermissionCache` (permissions stored in Redis/memory, not JWT)
   - Generate lean JWT via `IJwtService` (only identity claims: ID, username, tenantId, hierarchyPath)
   - Generate refresh token (random, stored in DB)
7. **Audit**: Log successful login via `IAuditService`

### JWT Token Claims

The JWT is intentionally **lean** — no permissions in the token:

```
{
  "sub": "{adminId}",
  "username": "{username}",
  "tenantId": "{tenantId}",      // null for system admins
  "hierarchyPath": "{path}",     // tenant hierarchy for data scoping
  "iat": 1234567890,
  "exp": 1234571490               // 1 hour expiry
}
```

Permissions are resolved server-side from `IAdminPermissionCache` on each request.

### Refresh Token Flow

1. Client sends expired access token + refresh token
2. Handler validates refresh token (exists, not expired, not revoked, matches admin)
3. Generates new access token + new refresh token (rotation)
4. Old refresh token is revoked
5. Returns new token pair

### Session Management

Each refresh token represents a **session**:
- `DeviceInfo` — user agent string
- `IpAddress` — client IP at login time
- `CreatedAt` — when the session started
- `IsActive` — whether the session is valid

Admins can:
- **List all active sessions** — see all devices where they're logged in
- **Revoke a specific session** — logout from a specific device
- **Revoke all sessions** — logout from everywhere except current

### Lockout Policy

Configured via `SecurityOptions`:

```csharp
public class SecurityOptions
{
    public int MaxFailedAttempts { get; set; } = 5;
    public int LockoutMinutes { get; set; } = 15;
}
```

After 5 failed attempts → account locked for 15 minutes. Lockout clears automatically after the period.

---

## Frontend Integration

### Repository

```typescript
// modules/auth/src/data/repositories/AuthRepository.ts
async login(username: string, password: string, deviceInfo: string): Promise<TokenResponse> {
    const response = await api.post('/api/auth/admin/login', {
        username, password, deviceInfo
    });
    return response.data;
}

async refreshToken(refreshToken: string): Promise<TokenResponse> {
    const response = await api.post('/api/auth/admin/refresh', { refreshToken });
    return response.data;
}
```

### ViewModel

```typescript
// modules/auth/src/presentation/viewmodels/useSignInViewModel.ts
const loginMutation = useMutation({
    mutationFn: (data) => authRepo.login(data.username, data.password, deviceInfo),
    onSuccess: (response) => {
        if (response.requires2FA) {
            // Navigate to 2FA verify step
        } else {
            authStore.login(response.accessToken, response.refreshToken);
            router.push('/dashboard');
        }
    }
});
```

### API Interceptor (Auto-Refresh)

The API service automatically refreshes tokens on 401 responses:

```typescript
// core/network/apiService.ts
api.interceptors.response.use(
    response => response,
    async (error) => {
        if (error.response?.status === 401 && !error.config._retry) {
            error.config._retry = true;
            const newTokens = await authRepo.refreshToken(getRefreshToken());
            authStore.updateTokens(newTokens);
            return api(error.config); // Retry original request
        }
        throw error;
    }
);
```

---

## Security Features

| Feature | Implementation |
|---------|---------------|
| **Password Hashing** | bcrypt via `IPasswordHasher` |
| **Account Lockout** | Configurable max attempts + lockout duration |
| **Lean JWT** | No permissions in token — server-side cache only |
| **Token Rotation** | New refresh token on every refresh (old one revoked) |
| **Device Tracking** | UserAgent + IP stored per session |
| **Audit Trail** | Every login attempt (success/failure) logged |
| **2FA Gating** | Login returns challenge instead of tokens when 2FA enabled |

---

## Related Features

- [Two-Factor Authentication](two-factor-auth.md) — 2FA setup, verify, disable
- [Session Management](session-management.md) — Active sessions, revoke
- [Profile Management](profile-management.md) — Update profile, avatar, change password
