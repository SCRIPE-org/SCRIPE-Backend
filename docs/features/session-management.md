# Session Management

> Active session tracking, device info, and remote session revocation.

---

## Overview

Every successful login (or 2FA verification) creates a **session** represented by a `RefreshToken` entity. Operational Users can view all their active sessions across devices and revoke them individually or all other sessions at once.

---

## Architecture

```mermaid
flowchart LR
    Login[Login/2FA Verify] --> RT[Create RefreshToken]
    RT --> DB[(Database)]
    
    subgraph "Session Operations"
        List[GET /sessions] --> DB
        Revoke[DELETE /sessions/:id] --> DB
        RevokeAll[POST /sessions/revoke-all] --> DB
    end
```

---

## API Endpoints

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `GET` | `/api/v1/auth/user/sessions` | ✅ | List all active sessions |
| `DELETE` | `/api/v1/auth/user/sessions/{tokenId}` | ✅ | Revoke specific session |
| `POST` | `/api/v1/auth/user/sessions/revoke-all` | ✅ | Revoke all except current |

---

## Backend Implementation

### Session Data Model

Each session stores:

| Field | Description |
|-------|-------------|
| `Token` | Hashed refresh token |
| `DeviceInfo` | User-Agent string (browser, OS) |
| `IpAddress` | Client IP at login time |
| `CreatedAt` | When the session started |
| `ExpiresAt` | Rolling session expiry, capped by `AbsoluteExpiresAt` |
| `IsActive` | Whether the session is valid |
| `UserId` | Operational User who owns this session. Customer sessions use `CustomerAccountId` instead. |

### List Sessions

1. Query all `RefreshToken` records where `UserId = currentUser` and `IsActive = true`
2. Return device info, IP, creation date, and whether it's the current session

### Revoke Session

1. Find the `RefreshToken` by ID
2. Verify it belongs to the current User
3. Record the revocation in `RevokedAt`
4. If the User tries to use this token again → 401 Unauthorized

### Revoke All Sessions

1. Match the current User's refresh token against their active sessions.
2. Revoke the other sessions and invalidate their access tokens.
3. If no current refresh token matches, revocation also covers the current session. The client may need to sign in again.

---

## Frontend Integration

### Repository

```typescript
async getSessions(): Promise<ActiveSession[]> {
    const response = await api.get('/api/v1/auth/user/sessions');
    return response.data;
}

async revokeSession(sessionId: string): Promise<void> {
    await api.delete(`/api/v1/auth/user/sessions/${sessionId}`);
}

async revokeAllSessions(): Promise<void> {
    await api.post('/api/v1/auth/user/sessions/revoke-all', {});
}
```

### View

The sessions page (`/account/sessions`) shows:
- All active sessions with device icon, browser info, IP address, and login time
- "This device" badge on the current session
- Revoke button on each session
- "Revoke All" button to logout from everywhere else

---

## Related Features

- [Authentication](authentication.md) — Sessions created at login
- [Two-Factor Authentication](two-factor-auth.md) — Sessions created after 2FA verify
- [Profile Management](profile-management.md) — Sessions page in profile section
