# Profile Management

> Self-service profile updates, avatar upload/remove, and password changes.

---

## Overview

Authenticated admins can view and update their own profile (name, email, phone), upload or remove a profile avatar, and change their password. These are self-service operations — no special permissions required beyond being authenticated.

---

## API Endpoints

| Method | Route | Auth | Description |
|--------|-------|------|-------------|
| `GET` | `/api/auth/admin/me` | ✅ | Get current admin profile |
| `PUT` | `/api/auth/admin/me` | ✅ | Update own profile |
| `POST` | `/api/auth/admin/me/avatar` | ✅ | Upload/replace avatar |
| `DELETE` | `/api/auth/admin/me/avatar` | ✅ | Remove avatar |
| `POST` | `/api/admins/change-password` | ✅ | Change own password |

---

## Backend Implementation

### Get My Profile

Returns the current admin's information:
- Username, email, full name, phone
- Avatar URL
- Tenant info (name, ID)
- Role names
- 2FA status
- Last login timestamp

### Update Profile

1. Validate input (email format, phone format)
2. Check email uniqueness (if changed)
3. Update admin entity fields
4. Save changes + audit log

### Avatar Upload

1. Validate file: extension whitelist (jpg, png, webp), max size, content-type check
2. Generate unique filename with admin ID prefix
3. Save to configured storage path (`/uploads/avatars/`)
4. Update admin's `AvatarUrl` field
5. If replacing existing avatar: delete old file

### Avatar Remove

1. Delete file from storage
2. Set admin's `AvatarUrl` to null

### Change Password

1. Verify current password via `IPasswordHasher.Verify()`
2. Validate new password meets requirements (min length, complexity)
3. Hash new password via `IPasswordHasher.Hash()`
4. Update admin's `PasswordHash`
5. Audit log the password change event

---

## Frontend Integration

### Profile Module Structure

```
modules/profile/
├── src/
│   ├── domain/
│   │   ├── entities/        # Profile, SecurityLog entities
│   │   └── interfaces/     # IProfileRepository
│   ├── data/
│   │   └── repositories/   # ProfileRepository (API calls)
│   └── presentation/
│       ├── viewmodels/
│       │   ├── useProfileViewModel.ts     # Profile info
│       │   ├── useSecurityViewModel.ts    # 2FA, password change
│       │   ├── useSessionsViewModel.ts    # Active sessions
│       │   └── useActivityLogViewModel.ts # Security activity
│       ├── views/
│       │   ├── ProfileView.tsx           # Main profile page
│       │   ├── ProfileSecurityView.tsx   # Security settings
│       │   ├── ProfileSessionsView.tsx   # Sessions list
│       │   └── ProfileActivityView.tsx   # Activity log
│       └── components/
│           ├── AvatarUpload.tsx
│           ├── PasswordChangeDialog.tsx
│           ├── TwoFactorSetupDialog.tsx
│           └── TwoFactorDisableDialog.tsx
```

### View/ViewModel Pattern

```typescript
// Pure UI view (~60 lines)
export function ProfileView() {
    const vm = useProfileViewModel();
    return (
        <div>
            <AvatarUpload avatar={vm.avatar} onUpload={vm.uploadAvatar} />
            <ProfileForm {...vm.profileForm} />
        </div>
    );
}

// ViewModel handles all logic
export function useProfileViewModel() {
    const repo = container.profileRepository;
    const profile = useQuery({ queryKey: ['profile'], queryFn: () => repo.getMe() });
    const updateMutation = useMutation({ mutationFn: repo.updateProfile });
    // ...returns everything the view needs
}
```

---

## Security

| Feature | Implementation |
|---------|---------------|
| **Self-service only** | Admins can only edit their own profile |
| **Password verification** | Must provide current password to change it |
| **File validation** | Extensions, size, content-type all validated |
| **Email uniqueness** | Prevents duplicate emails across admins |
| **Audit trail** | Profile changes and password changes logged |

---

## Related Features

- [Authentication](authentication.md) — GetMe returns profile data
- [Two-Factor Authentication](two-factor-auth.md) — 2FA setup/disable in security section
- [Session Management](session-management.md) — Sessions page in profile
- [Admin Management](admin-management.md) — Admin profiles managed by other admins
