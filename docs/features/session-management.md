# Session Management

> Active session tracking, device info, and remote session revocation.

---

## Overview

Every successful login (or 2FA verification) creates a **session** represented by a `RefreshToken` entity. Admins can view all their active sessions across devices and revoke them individually or all at once.

---

## Architecture

```mermaid
flowchart LR
    Login[Login/2FA Verify] --> RT[Create RefreshToken]
    RT --> DB[(Database)]
    
    subgraph "Session Operations"
        List[GET /sessions] --> DB
        Revoke[DELETE /sessions/:id] --> DB
        RevokeAll[DELETE /sessions] --> DB
    end
```

---

## API Endpoints

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `GET` | `/api/auth/admin/sessions` | ✅ | List all active sessions |
| `DELETE` | `/api/auth/admin/sessions/{id}` | ✅ | Revoke specific session |
| `DELETE` | `/api/auth/admin/sessions` | ✅ | Revoke all except current |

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
| `ExpiresAt` | Token expiration (7 days from creation) |
| `IsActive` | Whether the session is valid |
| `AdminId` | Which admin owns this session |

### List Sessions

1. Query all `RefreshToken` records where `AdminId = currentAdmin` and `IsActive = true`
2. Return device info, IP, creation date, and whether it's the current session

### Revoke Session

1. Find the `RefreshToken` by ID
2. Verify it belongs to the current admin
3. Set `IsActive = false`
4. If the admin tries to use this token again → 401 Unauthorized

### Revoke All Sessions

1. Find all active `RefreshToken` records for the current admin
2. Exclude the current session (identified by the token in the Authorization header)
3. Set `IsActive = false` on all others
4. The admin stays logged in on the current device only

---

## Frontend Integration

### Repository

```typescript
async getSessions(): Promise<ActiveSession[]> {
    const response = await api.get('/api/auth/admin/sessions');
    return response.data;
}

async revokeSession(sessionId: string): Promise<void> {
    await api.delete(`/api/auth/admin/sessions/${sessionId}`);
}

async revokeAllSessions(): Promise<void> {
    await api.delete('/api/auth/admin/sessions');
}
```

### View

The sessions page (`/profile/sessions`) shows:
- All active sessions with device icon, browser info, IP address, and login time
- "This device" badge on the current session
- Revoke button on each session
- "Revoke All" button to logout from everywhere else

---

## Related Features

- [Authentication](authentication.md) — Sessions created at login
- [Two-Factor Authentication](two-factor-auth.md) — Sessions created after 2FA verify
- [Profile Management](profile-management.md) — Sessions page in profile section
