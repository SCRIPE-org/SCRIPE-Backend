# User Management

> Full CRUD, bulk operations, role assignment, impersonation, transfer, and protection.

---

## Overview

User management controls the operational User lifecycle — creating, updating, deactivating, and soft-deleting users. It includes role assignment, bulk operations (activate/deactivate/delete), impersonation for support, inter-tenant transfers, and a protection flag system that prevents accidental deletion of key accounts.

---

## Architecture

```mermaid
flowchart TB
    subgraph "UsersController"
        CRUD[CRUD Operations]
        BULK[Bulk Operations]
        ROLES[Role Assignment]
        SPECIAL[Transfer]
    end
    subgraph "UserAuthController"
        Support[Impersonate]
    end
    
    subgraph "Command Handlers"
        Create[CreateUserCommandHandler]
        Update[UpdateUserCommandHandler]
        Delete[DeleteUserCommandHandler]
        BulkStatus[BulkUpdateUsersStatusCommandHandler]
        BulkDelete[BulkDeleteUsersCommandHandler]
        AssignRole[AssignRoleToUserCommandHandler]
        SyncRoles[SyncUserRolesCommandHandler]
        Impersonate[ImpersonateUserCommandHandler]
        Transfer[TransferUserCommandHandler]
    end
    
    subgraph "Query Handlers"
        GetAll[GetUsersQueryHandler]
        GetById[GetUserByIdQueryHandler]
        GetRoles[GetUserRolesQueryHandler]
    end
    
    CRUD --> Create & Update & Delete
    BULK --> BulkStatus & BulkDelete
    ROLES --> AssignRole & SyncRoles
    SPECIAL --> Transfer
    Support --> Impersonate
```

---

## API Endpoints

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/api/v1/users` | `users.view` | List users (paginated, filtered) |
| `GET` | `/api/v1/users/byTenantId/{tenantId}` | `users.view` | Users by tenant ID |
| `GET` | `/api/v1/users/current-tenant` | `users.view` | Users in my tenant |
| `GET` | `/api/v1/users/{id}` | `users.view` | Get user by ID |
| `GET` | `/api/v1/users/{id}/roles` | `users.view` | Get user's roles |
| `POST` | `/api/v1/users` | `users.create` | Create user (explicit tenant) |
| `POST` | `/api/v1/users/current-tenant` | `users.create` | Create user in my tenant |
| `PUT` | `/api/v1/users/{id}` | `users.update` | Update user |
| `DELETE` | `/api/v1/users/{id}` | `users.delete` | Soft-delete user |
| `PATCH` | `/api/v1/users/{id}/active` | `users.update` | Toggle active status |
| `POST` | `/api/v1/users/{id}/change-password` | — | Change own password |
| `POST` | `/api/v1/users/{id}/reset-password` | `users.reset_password` | Reset a User’s password |
| `POST` | `/api/v1/users/{id}/roles` | `users.assign_roles` | Assign role |
| `DELETE` | `/api/v1/users/{id}/roles/{roleId}` | `users.assign_roles` | Remove role |
| `POST` | `/api/v1/users/{id}/roles/sync` | `users.assign_roles` | Sync all roles (replace) |
| `POST` | `/api/v1/users/bulk/activate` | `users.update` | Bulk activate selected |
| `POST` | `/api/v1/users/bulk/deactivate` | `users.update` | Bulk deactivate selected |
| `POST` | `/api/v1/users/bulk/delete` | `users.delete` | Bulk soft-delete selected |
| `POST` | `/api/v1/auth/user/impersonate/{id}` | `users.impersonate` + Sudo | Impersonate user |
| `POST` | `/api/v1/users/{id}/transfer` | `users.transfer` | Transfer to another tenant |
| `POST` | `/api/v1/users/transfer-protection` | `users.update` | Transfer protection flag |

---

## Backend Implementation

### Create User

1. Validate input (username uniqueness, email format)
2. Hash password via `IPasswordHasher`
3. Set tenant ID (from JWT for "current-tenant" or from request for explicit)
4. Create `User` entity with default values
5. Persist + audit log

### Role Assignment Patterns

- Assign a role by adding a `UserRole` record.
- Remove a role by deleting its `UserRole` record.
- Sync roles to replace the User’s assignments with the supplied set.

### Bulk Operations

Bulk actions support two selection modes.
1. **Selected**: Operates on a list of encrypted IDs
2. **All Matching**: Operates on all records matching current filters (for "select all" across pages)

Protected users are excluded from bulk operations.

### Impersonation

1. Require `users.impersonate` and Sudo elevation.
2. Issue an operational token for the target User with the acting User’s ID in `imp`.
3. Call `POST /api/v1/auth/user/stop-impersonation` to request restoration of the original session, subject to revocation checks.

### Transfer

1. Verify the target tenant exists and the requesting user has access
2. Update user's `TenantId` to the new tenant
3. Remove all existing roles (they belong to the old tenant)
4. The user will need new roles assigned in the new tenant

### Protection Flag

Protected Users cannot be deleted, deactivated or included in bulk operations.

Protection can be transferred from one user to another within the same tenant.

---

## Frontend Integration

The `src/modules/user/identity/users` frontend module serves the operational `/users` page and uses the `users.*` permissions. The `/customer-accounts` page uses `customer-accounts.*` and manages customer-facing accounts separately.

## Related Features

- [Role Management](role-management.md) — Roles assigned to users
- [Permission System](permission-system.md) — Permissions checked for user operations
- [Tenant Management](tenant-management.md) — Users belong to tenants
