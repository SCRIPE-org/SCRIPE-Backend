# 🛡️ Defense-in-Depth Security

> P6: CSRF protection, per-user rate limiting, and request replay prevention.

---

## Overview

Three layered security mechanisms protect mutating API requests:

| Layer | Threat Mitigated | Response |
|-------|-----------------|----------|
| **CSRF** | Cross-site request forgery | `403 CSRF_VALIDATION_FAILED` |
| **Rate Limiting** | Brute force / abuse | `429 Too Many Requests` |
| **Replay Protection** | Request interception + replay | `409 REQUEST_REPLAY_DETECTED` |

---

## CSRF Double-Submit Cookie (P6.1)

### How It Works

```mermaid
sequenceDiagram
    participant Browser
    participant Frontend
    participant Backend

    Note over Backend: Login succeeds
    Backend->>Browser: Set-Cookie: csrf_token=<random> (HttpOnly: false)
    Backend->>Browser: Set-Cookie: refresh_token=<jwt> (HttpOnly: true)

    Note over Frontend: Mutating request (POST/PUT/PATCH/DELETE)
    Frontend->>Frontend: Read csrf_token from document.cookie
    Frontend->>Backend: POST /api/... + X-CSRF-Token: <value>
    Backend->>Backend: Compare cookie === header (constant-time)
    Backend->>Frontend: 200 OK (or 403 if mismatch)
```

### Key Files

| File | Role |
|------|------|
| `Middleware/CsrfMiddleware.cs` | Validates cookie === header on mutating requests |
| `Middleware/CookieAuthMiddleware.cs` | Sets `csrf_token` cookie on login, clears on logout |
| `frontend/src/core/services/api.service.ts` | Reads cookie, sends `X-CSRF-Token` header |

### Security Details

- **Token generation:** 32 bytes from `RandomNumberGenerator`, base64url encoded
- **Comparison:** `CryptographicOperations.FixedTimeEquals` (prevents timing attacks)
- **Cookie flags:** `Secure: true`, `SameSite: Strict`, `HttpOnly: false` (JS must read it)
- **Skips:** GET, HEAD, OPTIONS (safe methods) and unauthenticated requests

---

## Per-User Rate Limiting (P6.2)

### Policies

| Policy | Limit | Window | Partition | Applied To |
|--------|-------|--------|-----------|------------|
| `Global` | 1000/min | Fixed | Global | All endpoints |
| `PerIp` | 60/min | Fixed | By IP | All endpoints |
| `Login` | 10/5min | Fixed | By IP | Auth controllers |
| `per-user` | 100/min | Sliding (6 segments) | By user ID | Business controllers |
| `export-heavy` | 5/min | Fixed | By user ID | Export endpoints |

### Configuration

```json
// appsettings.json
{
  "RateLimiting": {
    "Enabled": true,
    "GlobalLimit": 1000,
    "PerIpLimit": 60,
    "LoginLimit": 10,
    "PerUserLimit": 100,
    "ExportHeavyLimit": 5
  }
}
```

### Usage on Controllers

```csharp
// Auth controller (brute force protection)
[EnableRateLimiting("Login")]
public class UserAuthController : ControllerBase { }

// Business controller (per-user throttling)
[EnableRateLimiting("per-user")]
public class ProductsController : ControllerBase { }

// Export endpoint (expensive operation throttling)
[EnableRateLimiting("export-heavy")]
[HttpGet("export")]
public async Task<IActionResult> ExportCsv() { }
```

> **Note:** The CLI templates (`EntityController.cs.hbs`, `FeatureController.cs.hbs`) automatically include `[EnableRateLimiting("per-user")]` on all generated controllers.

---

## Request Replay Protection (P6.3)

### How It Works

```mermaid
sequenceDiagram
    participant Frontend
    participant Backend
    participant Cache

    Frontend->>Backend: POST /api/orders + X-Request-Timestamp + X-Request-Nonce
    Backend->>Backend: |server_time - timestamp| < 5 min?
    Backend->>Cache: Has nonce been seen?
    Cache-->>Backend: No
    Backend->>Cache: Store nonce (TTL: 10 min)
    Backend->>Frontend: 200 OK

    Note over Frontend: Attacker replays same request
    Frontend->>Backend: POST /api/orders (same headers)
    Backend->>Cache: Has nonce been seen?
    Cache-->>Backend: Yes!
    Backend->>Frontend: 409 REQUEST_REPLAY_DETECTED
```

### Headers

| Header | Value | Purpose |
|--------|-------|---------|
| `X-Request-Timestamp` | Epoch milliseconds | Reject stale requests (>5 min drift) |
| `X-Request-Nonce` | UUID v4 | Reject duplicate requests |

### Gradual Rollout

If headers are missing, the request is **allowed** (not rejected). This enables backward compatibility with older clients during rollout.

### Key Files

| File | Role |
|------|------|
| `Middleware/ReplayProtectionMiddleware.cs` | Validates timestamp + nonce uniqueness via `ICacheService` |
| `frontend/src/core/services/api.service.ts` | Sends timestamp + nonce on POST/PUT/PATCH/DELETE |

---

## Middleware Pipeline Order

```
app.UseAuthentication();
app.UseAuthorization();
app.UseCsrf();                    ← P6.1 (needs auth context)
app.UseReplayProtection();        ← P6.3 (needs auth context)
app.UseTenantContextValidation();
```

CSRF and Replay middlewares are placed **after** authentication so they can check `context.User.Identity.IsAuthenticated` and skip unauthenticated requests.

---

## Error Responses

| Code | Error Code | When |
|------|-----------|------|
| `403` | `CSRF_VALIDATION_FAILED` | Cookie missing, header missing, or mismatch |
| `400` | `INVALID_TIMESTAMP` | Non-numeric timestamp header |
| `400` | `STALE_REQUEST` | Timestamp > 5 minutes from server time |
| `409` | `REQUEST_REPLAY_DETECTED` | Nonce already seen in cache |
| `429` | — | Rate limit exceeded |
