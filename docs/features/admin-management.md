# Admin Management

> Full CRUD, bulk operations, role assignment, impersonation, transfer, and protection.

---

## Overview

Admin management provides complete lifecycle control for admin users — creating, updating, deactivating, and soft-deleting admins. It includes role assignment, bulk operations (activate/deactivate/delete), impersonation for support, inter-tenant transfers, and a protection flag system that prevents accidental deletion of key accounts.

---

## Architecture

```mermaid
flowchart TB
    subgraph "AdminsController"
        CRUD[CRUD Operations]
        BULK[Bulk Operations]
        ROLES[Role Assignment]
        SPECIAL[Impersonate/Transfer]
    end
    
    subgraph "Command Handlers"
        Create[CreateAdminCommandHandler]
        Update[UpdateAdminCommandHandler]
        Delete[DeleteAdminCommandHandler]
        BulkStatus[BulkUpdateStatusHandler]
        BulkDelete[BulkDeleteHandler]
        AssignRole[AssignRoleHandler]
        SyncRoles[SyncRolesHandler]
        Impersonate[ImpersonateHandler]
        Transfer[TransferHandler]
    end
    
    subgraph "Query Handlers"
        GetAll[GetAdminsQueryHandler]
        GetById[GetAdminByIdHandler]
        GetRoles[GetAdminRolesHandler]
    end
    
    CRUD --> Create & Update & Delete
    BULK --> BulkStatus & BulkDelete
    ROLES --> AssignRole & SyncRoles
    SPECIAL --> Impersonate & Transfer
```

---

## API Endpoints

| Method | Route | Permission | Description |
|--------|-------|------------|-------------|
| `GET` | `/api/admins` | `admins.view` | List admins (paginated, filtered) |
| `GET` | `/api/admins/tenant/{id}` | `admins.view` | Admins by tenant ID |
| `GET` | `/api/admins/my-tenant` | `admins.view` | Admins in my tenant |
| `GET` | `/api/admins/{id}` | `admins.view` | Get admin by ID |
| `GET` | `/api/admins/{id}/roles` | `admins.view` | Get admin's roles |
| `POST` | `/api/admins` | `admins.create` | Create admin (explicit tenant) |
| `POST` | `/api/admins/my-tenant` | `admins.create` | Create admin in my tenant |
| `PUT` | `/api/admins/{id}` | `admins.update` | Update admin |
| `DELETE` | `/api/admins/{id}` | `admins.delete` | Soft-delete admin |
| `POST` | `/api/admins/{id}/activate` | `admins.update` | Toggle active status |
| `POST` | `/api/admins/change-password` | — | Change own password |
| `POST` | `/api/admins/{id}/reset-password` | `admins.update` | Reset admin's password (super admin) |
| `POST` | `/api/admins/{id}/roles` | `admins.assign_role` | Assign role |
| `DELETE` | `/api/admins/{id}/roles/{roleId}` | `admins.remove_role` | Remove role |
| `PUT` | `/api/admins/{id}/roles/sync` | `admins.assign_role` | Sync all roles (replace) |
| `POST` | `/api/admins/bulk/activate` | `admins.update` | Bulk activate selected |
| `POST` | `/api/admins/bulk/deactivate` | `admins.update` | Bulk deactivate selected |
| `POST` | `/api/admins/bulk/delete` | `admins.delete` | Bulk soft-delete selected |
| `POST` | `/api/admins/{id}/impersonate` | `admins.impersonate` | Impersonate admin |
| `POST` | `/api/admins/{id}/transfer` | `admins.transfer` | Transfer to another tenant |
| `POST` | `/api/admins/transfer-protection` | `admins.update` | Transfer protection flag |

---

## Backend Implementation

### Create Admin

1. Validate input (username uniqueness, email format)
2. Hash password via `IPasswordHasher`
3. Set tenant ID (from JWT for "my-tenant" or from request for explicit)
4. Create `Admin` entity with default values
5. Persist + audit log

### Role Assignment Patterns

**Assign Role**: Add a single `AdminRole` junction record  
**Remove Role**: Remove the `AdminRole` junction record  
**Sync Roles (Nuke & Pave)**: Remove ALL existing roles, add the provided list — prevents manual one-by-one management

### Bulk Operations

Three variants for each operation:
1. **Selected**: Operates on a list of encrypted IDs
2. **All Matching**: Operates on all records matching current filters (for "select all" across pages)
3. Protected admins are always excluded from bulk operations

### Impersonation

1. Verify the requesting admin has `admins.impersonate` permission
2. Generate a new JWT for the target admin (with their identity + permissions)
3. The original admin's session remains valid — they can "return" to their own session

### Transfer

1. Verify the target tenant exists and the requesting admin has access
2. Update admin's `TenantId` to the new tenant
3. Remove all existing roles (they belong to the old tenant)
4. The admin will need new roles assigned in the new tenant

### Protection Flag

Certain admins (e.g., the initial super admin) can be "protected" — they cannot be:
- Deleted
- Deactivated
- Bulk-operated on

Protection can be transferred from one admin to another within the same tenant.

---

## Frontend Integration

### Module Structure

```
modules/system/admin/
├── src/
│   ├── domain/entities/        # Admin entity (Zod schema)
│   ├── data/repositories/      # AdminRepository
│   └── presentation/
│       ├── viewmodels/
│       │   ├── useAdminManagementViewModel.ts  # Orchestrator
│       │   ├── useStatisticsViewModel.ts       # Stats cards
│       │   └── useFilterViewModel.ts           # Filters
│       ├── views/
│       │   └── AdminManagementView.tsx         # Pure UI
│       └── components/
│           ├── StatisticsSection.tsx
│           └── FilterSection.tsx
```

### CRUD View Pattern

```typescript
export function AdminManagementView() {
    const vm = useAdminManagementViewModel();
    return (
        <div>
            <StatisticsSection {...vm.statistics} />
            <FilterSection {...vm.filters} />
            <GenericCrudView crud={vm.table} columns={vm.columns} />
        </div>
    );
}
```

---

## Related Features

- [Role Management](role-management.md) — Roles assigned to admins
- [Permission System](permission-system.md) — Permissions checked for admin operations
- [Tenant Management](tenant-management.md) — Admins belong to tenants
