# User Authentication

> User registration, login, email/phone verification, password reset, external providers, and 2FA.

---

## Overview

The User Authentication system mirrors the Admin Authentication system but is designed for end-users (clients, customers). It supports email/password registration, phone/email OTP verification, password reset via OTP, external provider login (Google, Facebook, Apple, Microsoft), and 2FA via TOTP.

---

## API Endpoints

### Auth (`/api/auth/user`)

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/login` | ❌ | User login |
| `POST` | `/register` | ❌ | Register new user |
| `POST` | `/refresh` | ❌ | Refresh access token |
| `POST` | `/logout` | ✅ | Logout (revoke refresh token) |
| `POST` | `/external-login` | ❌ | Login via external provider |

### Verification (`/api/auth/user/verify`)

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/email/send` | ❌ | Send email verification OTP |
| `POST` | `/email` | ❌ | Verify email with OTP |
| `POST` | `/phone/send` | ✅ | Send phone verification OTP |
| `POST` | `/phone` | ✅ | Verify phone with OTP |

### Password Reset (`/api/auth/user/password`)

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/forgot` | ❌ | Request password reset (sends OTP) |
| `POST` | `/reset` | ❌ | Reset password with OTP |

### Two-Factor Auth (`/api/auth/user/2fa`)

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `POST` | `/enable` | ✅ | Enable 2FA — returns QR + backup codes |
| `POST` | `/confirm` | ✅ | Confirm 2FA setup |
| `POST` | `/verify` | ❌ | Verify 2FA during login |
| `POST` | `/disable` | ✅ | Disable 2FA |

### Management (`/api/users`)

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/` | `users.view` | List users (paginated) |
| `GET` | `/{id}` | `users.view` | Get user by ID |
| `POST` | `/` | `users.create` | Create user (admin-initiated) |
| `PUT` | `/{id}` | `users.update` | Update user |
| `DELETE` | `/{id}` | `users.delete` | Soft-delete user |
| `POST` | `/bulk/activate` | `users.update` | Bulk activate |
| `POST` | `/bulk/deactivate` | `users.update` | Bulk deactivate |
| `POST` | `/bulk/delete` | `users.delete` | Bulk delete |

---

## Backend Implementation

### Registration

1. Validate input (email uniqueness, password strength)
2. Hash password
3. Create `User` entity (`EmailVerified = false`, `PhoneVerified = false`)
4. Optionally send verification email OTP
5. Return user ID (no tokens until verified, depending on config)

### Email/Phone Verification

1. Generate 6-digit OTP via `IOtpService`
2. Store OTP in `OtpCode` entity with expiration (default 10 minutes)
3. Send via email service or SMS service
4. User submits OTP → verify against stored code
5. Mark `EmailVerified = true` or `PhoneVerified = true`
6. Rate limit: configurable cooldown between OTP sends (e.g., 60 seconds)

### Password Reset

1. User requests reset with email → OTP sent
2. User submits email + OTP + new password
3. Verify OTP, hash new password, update user
4. Invalidate all existing sessions (security)

### External Login (OAuth)

Supports external identity providers:

| Provider | Token Validation |
|----------|-----------------|
| Google | Verify Google ID token via Google API |
| Facebook | Verify access token via Graph API |
| Apple | Verify Apple JWT |
| Microsoft | Verify Microsoft ID token |

Flow:
1. Client authenticates with provider, receives ID token
2. Send token to `/api/auth/user/external-login`
3. Backend validates token, extracts email/name
4. Find or create User entity
5. Issue JWT + refresh token

### User vs Admin Auth

| Feature | Admin Auth | User Auth |
|---------|-----------|-----------|
| Registration | Admin-created only | Self-registration |
| Email Verify | Not required | Required (configurable) |
| External Login | Not supported | Google, Facebook, Apple, Microsoft |
| Password Reset | Admin resets | Self-service via OTP |
| 2FA | TOTP only | TOTP only |
| Permissions | Dynamic RBAC | Basic role-based |
| JWT Guard | `[AdminOnly]` | `[UserOnly]` |

---

## Frontend Integration

> Note: The user-facing frontend is typically a separate application (mobile app, customer portal). The admin panel manages users via the `UsersController`.

### Admin Panel — User Management

```
modules/system/users/ (if implemented)
├── src/
│   ├── data/repositories/      # UserRepository
│   └── presentation/
│       ├── viewmodels/
│       │   └── useUserManagementViewModel.ts
│       ├── views/
│       │   └── UserManagementView.tsx
│       └── components/
│           └── UserTable.tsx
```

---

## Related Features

- [Authentication](authentication.md) — Admin auth pattern (base for user auth)
- [Two-Factor Authentication](two-factor-auth.md) — 2FA shared infrastructure
- [Admin Management](admin-management.md) — Admin-managed user accounts
