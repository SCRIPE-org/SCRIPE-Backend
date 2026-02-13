# Two-Factor Authentication (2FA)

> TOTP-based 2FA with QR code setup, backup codes, and replay prevention.

---

## Overview

The 2FA system uses TOTP (Time-based One-Time Password) compatible with Google Authenticator, Authy, and other authenticator apps. When enabled, login requires both password and a 6-digit code from the authenticator app. Backup codes are provided as a fallback for account recovery.

---

## Architecture

```mermaid
sequenceDiagram
    participant Client
    participant API
    participant Handler
    participant TfaService as ITfaService
    participant DB

    Note over Client,DB: Setup Flow
    Client->>API: POST /2fa/enable (password)
    API->>Handler: Enable2FACommand
    Handler->>TfaService: GenerateSecret()
    Handler->>TfaService: GenerateQrCode()
    Handler->>TfaService: GenerateBackupCodes()
    Handler-->>Client: { qrCode, secret, backupCodes }

    Note over Client,DB: Confirmation
    Client->>API: POST /2fa/confirm (password, code)
    API->>Handler: Confirm2FACommand
    Handler->>TfaService: VerifyCode(secret, code)
    Handler->>DB: Set IsTwoFactorEnabled = true
    Handler-->>Client: { success }

    Note over Client,DB: Login Verification
    Client->>API: POST /login (username, password)
    API-->>Client: { Requires2FA: true }
    Client->>API: POST /2fa/verify (code, password)
    API->>Handler: Verify2FACommand
    Handler->>TfaService: VerifyCode(secret, code)
    Handler-->>Client: { accessToken, refreshToken }
```

---

## API Endpoints

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/api/auth/admin/2fa/enable` | ✅ | Enable 2FA — returns QR code + backup codes |
| `POST` | `/api/auth/admin/2fa/confirm` | ✅ | Confirm 2FA setup (verify first code) |
| `POST` | `/api/auth/admin/2fa/verify` | ❌ | Verify 2FA code during login |
| `POST` | `/api/auth/admin/2fa/disable` | ✅ | Disable 2FA (password + OTP/backup code) |
| `POST` | `/api/auth/admin/2fa/backup-codes/regenerate` | ✅ | Regenerate backup codes |

---

## Backend Implementation

### Enable 2FA

1. Verify admin's password
2. Generate TOTP secret via `ITfaService.GenerateSecret()`
3. Generate QR code URL for authenticator app
4. Generate 10 backup codes (hashed before storage)
5. Store secret and backup codes (not yet active — `IsTwoFactorEnabled` remains `false`)
6. Return QR code + plaintext backup codes to client

### Confirm 2FA

1. Verify admin's password again
2. Verify the TOTP code from authenticator app via `ITfaService.VerifyCode()`
3. Set `IsTwoFactorEnabled = true` — 2FA is now active
4. Audit log the event

### Verify 2FA (Login)

1. Find admin, verify password
2. Verify TOTP code via `ITfaService.VerifyCode()`
3. **Replay prevention**: Check if code was used in last 60 seconds — reject if reused
4. If valid: generate JWT + refresh token (same as normal login)
5. If TOTP fails: try backup code via `ITfaService.VerifyBackupCode()`
6. If backup code matches: consume it (remove from stored list)

### Disable 2FA

1. Verify admin's password
2. Verify TOTP code **or** backup code (security: prevents disabling with just a stolen password)
3. Clear all 2FA data: `TwoFactorSecret`, `BackupCodesJson`, `IsTwoFactorEnabled = false`
4. Audit log whether a backup code was used

### Regenerate Backup Codes

1. Verify admin's password + current TOTP code
2. Generate 10 new backup codes
3. Replace old hashed codes in database
4. Return new plaintext codes

### ITfaService

```csharp
public interface ITfaService
{
    string GenerateSecret();
    string GenerateQrCodeUri(string secret, string email, string issuer);
    bool VerifyCode(string secret, string code);
    List<string> GenerateBackupCodes(int count = 10);
    string HashBackupCode(string code);
    bool VerifyBackupCode(string code, IEnumerable<string> hashedCodes);
}
```

---

## Frontend Integration

### Setup Flow (Profile Security View)

1. User clicks "Enable 2FA" → dialog opens
2. Enter password → call `POST /2fa/enable`
3. Display QR code + backup codes (with download option)
4. User scans QR, enters 6-digit code → call `POST /2fa/confirm`
5. 2FA is active

### Login Flow (SignIn View)

1. Login returns `{ Requires2FA: true }`
2. UI shows OTP input (6 digits, LTR direction, premium styling)
3. User enters code → call `POST /2fa/verify`
4. On success: tokens stored, redirect to dashboard

### Disable Flow (Profile Security View)

1. User clicks "Disable 2FA" → 2-step dialog opens
2. **Step 1**: Enter password → click "Next"
3. **Step 2**: Enter OTP code **or** toggle to backup code input
4. Call `POST /2fa/disable` with password + code
5. 2FA is removed

---

## Security Features

| Feature | Implementation |
|---------|---------------|
| **TOTP Standard** | RFC 6238 — 30-second time windows |
| **Replay Prevention** | Codes tracked for 60 seconds — cannot be reused |
| **Backup Codes** | 10 codes, bcrypt-hashed in DB, consumed on use |
| **Disable Protection** | Requires password + OTP/backup code to disable |
| **Secure Storage** | Secret and backup codes stored encrypted |

---

## Related Features

- [Authentication](authentication.md) — Login flow that triggers 2FA
- [Session Management](session-management.md) — Sessions created after 2FA verify
- [Profile Management](profile-management.md) — 2FA settings in security section
