# Enterprise ERP Architecture Analysis

> **Document Type**: System Analysis & Architecture Proposal  
> **Application**: Contract Management System → Enterprise ERP/Supply Chain  
> **Analysis Date**: January 2026

---

## Executive Summary

This document provides an honest, deep analysis of the current Contract Management System architecture and proposes a transformation into an enterprise-grade, multi-tenant ERP system. The analysis reveals **critical architectural gaps** that must be addressed before the system can scale as a true enterprise application.

### Key Findings

| Area | Current State | Enterprise Requirement | Gap Severity |
|------|---------------|------------------------|--------------|
| **Multi-Tenancy** | Single-tenant with site hierarchy | Full hierarchical multi-tenant isolation | 🔴 Critical |
| **Permissions** | Page-level + role-based workflow | Action-level + field-level + data scope | 🔴 Critical |
| **Data Isolation** | Minimal (only SiteService has scoping) | Row-level security on all entities | 🔴 Critical |
| **User Hierarchy** | Flat Admin→Role→Permission | Delegated administration per tenant | 🟡 Major |
| **Module Structure** | Monolithic with service layer | Bounded contexts, ready for microservices | 🟡 Major |
| **Audit Trail** | Entity change tracking | Full action audit with reason/approval | 🟢 Minor |

---

## Part 1: Current State Audit

### 1.1 Current Permission System Architecture

```mermaid
graph TB
    subgraph "Current Permission Model"
        Admin[Admin Entity]
        Role[Role Entity]
        Permission[Permission Entity]
        PermissionGrant[PermissionGrant Junction]
        FormTypeActionGrant[FormTypeActionGrant]
        FormTypeStatusGrant[FormTypeStatusGrant]
    end
    
    Admin -->|has many| AdminRole
    AdminRole -->|belongs to| Role
    Role -->|grants via| PermissionGrant
    PermissionGrant -->|to| Permission
    Role -->|grants workflow via| FormTypeActionGrant
    Role -->|grants status via| FormTypeStatusGrant
    
    subgraph "Issues ❌"
        I1[No Site Scope on Role Assignment]
        I2[No Hierarchical Role Inheritance]
        I3[No Action-Level Permissions]
        I4[Global Permissions - No Tenant Isolation]
    end
```

#### Current Entity Analysis

**Admin Entity** ([Admin.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Domain/Entities/Authentication/Admin.cs))
```csharp
public class Admin : AuditEntity<Guid>
{
    public string Username { get; set; }
    public string Password { get; set; }
    public Guid SiteId { get; set; }          // ✅ Has site association
    public string MilitaryNumber { get; set; }
    public ICollection<AdminRole> AdminRole { get; set; }
}
```
> **Gap**: Admin has SiteId but this is purely informational. No logic enforces that admin can only manage data within their site hierarchy.

**Role Entity** ([Role.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Domain/Entities/Authentication/Role.cs))
```csharp
public class Role : AuditEntity<Guid>
{
    public string RoleName { get; set; }
    public string RoleDescription { get; set; }
    public string RoleCode { get; set; }
    public ICollection<AdminRole> AdminRole { get; set; }
}
```
> **Critical Gap**: Roles are GLOBAL. No SiteId, no hierarchy, no scope. "SuperAdmin" role grants same permissions whether assigned at root site or leaf site.

**PermissionGrant Entity** ([PermissionGrant.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Domain/Entities/Authentication/PermissionGrant.cs))
```csharp
public class PermissionGrant
{
    public Guid Id { get; set; }
    public string RoleName { get; set; }      // ❌ String reference, not FK
    public string PermissionName { get; set; } // ❌ String reference, not FK
}
```
> **Critical Gaps**: 
> - Uses string references instead of proper foreign keys
> - No SiteId scope
> - No action qualifiers (Read/Create/Update/Delete)

---

### 1.2 Current Data Isolation Analysis

#### Services WITH User Context:

| Service | Has CurrentUser | Site Filtering | Notes |
|---------|-----------------|----------------|-------|
| [SiteService](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/SiteService/SiteService.cs#17-334) | ✅ Yes | ✅ Partial | [GetUserSiteWithChildren](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/SiteService/SiteService.cs#141-209) filters by user's site hierarchy |
| [UserActionAndStatusService](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/UserActionAndStatusService.cs#16-79) | ✅ Yes | ❌ No | Loads permissions globally, no site scope |

#### Services WITHOUT User Context (Critical Security Gap):

| Service | Lines | Security Risk |
|---------|-------|---------------|
| [ContractService](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/ContractService/ContractService.cs#21-26) | 135 | 🔴 All contracts visible to all users |
| [InvoiceService](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/InvoiceService/InvoiceService.cs#22-27) | 182 | 🔴 All invoices visible to all users |
| `InvoiceItemService` | 250+ | 🔴 All invoice items visible to all users |
| [InvoiceItemDeliveryService](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/InvoiceItemDeliveryService/InvoiceItemDeliveryService.cs#15-309) | 350+ | 🔴 All deliveries visible to all users |
| [ProductService](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/ProductService/ProductService.cs#15-140) | 150+ | 🔴 All products visible to all users |
| `VendorService` | 100+ | 🔴 All vendors visible to all users |

```csharp
// CURRENT: ContractService.cs - NO data isolation
public async Task<ApiResponse<IEnumerable<ContractDto>>> GetAllContracts(...)
{
    var contracts = await _repository.FindAsync(x => x.IsDeleted == false);
    // ❌ No site filtering - returns ALL contracts in system
}
```

---

### 1.3 Current Frontend Authorization Analysis

**RouteGuard** ([route-guard.tsx](file:///e:/Contract-Management-System-Project/Contract-Management-System-Frontend/components/auth/route-guard.tsx))
- ✅ Checks authentication
- ✅ Checks page-level access via `allowedPages`
- ❌ No action-level permission checking
- ❌ Buttons (Create/Edit/Delete) are NOT conditionally rendered

**NavigationProvider** ([navigation-provider.tsx](file:///e:/Contract-Management-System-Project/Contract-Management-System-Frontend/providers/navigation-provider.tsx))
- ✅ Fetches menu items based on user permissions
- ✅ Caches navigation data in localStorage
- ❌ No granular permission checking within pages

```typescript
// CURRENT: Frontend shows all action buttons regardless of permissions
getActions: (vm, t, handleDelete) => [
  { label: t("common.view"), onClick: ... },
  { label: t("common.edit"), onClick: ... },    // ❌ Always visible
  { label: t("common.delete"), onClick: ... }, // ❌ Always visible
]
```

---

### 1.4 Current Permission Categories

From [PermissionSeed.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Context/PermissionSeed.cs):

```
Backoffice.ContractNode.Contract.create
Backoffice.ContractNode.Contract.update
Backoffice.ContractNode.Contract.remove
```

> **Gap**: These permissions exist as DEFINITIONS but are NOT ENFORCED anywhere in the service layer. They only control frontend menu visibility.

---

## Part 2: Critical Gaps Summary

### 2.1 Multi-Tenancy Gaps

| Gap | Impact | Current Behavior |
|-----|--------|------------------|
| No tenant isolation | Data leakage | User at Site A sees Site B data |
| No hierarchical visibility | Security breach | Child site admin sees parent site data |
| No delegated administration | Can't scale | Only SuperAdmin can create roles |
| Global roles | Permission creep | Role grants same access everywhere |

### 2.2 Permission System Gaps

| Gap | Impact | Current Behavior |
|-----|--------|------------------|
| No action-level enforcement | Security bypass | API accepts any action from authorized user |
| No data scope permissions | Data leakage | User sees all data, not just their scope |
| No field-level permissions | Over-exposure | Sensitive fields visible to all |
| String-based grants | Data integrity | Typos break permissions silently |

### 2.3 Architecture Gaps

| Gap | Impact | Current Behavior |
|-----|--------|------------------|
| Tightly coupled services | Hard to extract | Can't make modules independent |
| No event bus | Synchronous only | Operations block on completion |
| No caching strategy | Performance | Every request hits database |
| No API versioning | Breaking changes | Can't evolve API safely |

---

## Part 3: Enterprise Architecture Proposal

### 3.1 Hierarchical Multi-Tenant Model

```mermaid
graph TB
    subgraph "System Level"
        SystemAdmin[System Administrator<br/>No Site - Manages Platform]
    end
    
    subgraph "Tenant Level (Root Sites)"
        T1[Tenant 1 - Root Site A]
        T2[Tenant 2 - Root Site B]
    end
    
    subgraph "Organization Level (Child Sites)"
        T1O1[Site A1]
        T1O2[Site A2]
        T2O1[Site B1]
    end
    
    subgraph "Department Level"
        T1O1D1[Dept A1-1]
        T1O1D2[Dept A1-2]
    end
    
    SystemAdmin -->|Creates & Manages| T1
    SystemAdmin -->|Creates & Manages| T2
    T1 -->|Admin Delegates| T1O1
    T1 -->|Admin Delegates| T1O2
    T2 -->|Admin Delegates| T2O1
    T1O1 -->|Admin Delegates| T1O1D1
    T1O1 -->|Admin Delegates| T1O1D2
```

#### New User Types

| User Type | Site Association | Can Manage | Visibility Scope |
|-----------|-----------------|------------|------------------|
| **System Admin** | None (Platform-level) | All tenants, platform config | Global |
| **Tenant Admin** | Root Site | Child sites, roles, users | Own tenant tree |
| **Site Admin** | Any Site | Child sites, users within granted scope | Own site + descendants |
| **Site User** | Any Site | Only business operations | Own site (maybe children) |

---

### 3.2 Dynamic Permission System (RBAC + ABAC Hybrid)

#### Permission Model Design

```mermaid
erDiagram
    User ||--o{ UserRoleAssignment : has
    UserRoleAssignment }o--|| Role : references
    UserRoleAssignment }o--|| Site : "scoped to"
    
    Role ||--o{ RolePermission : has
    RolePermission }o--|| Permission : references
    
    Permission {
        Guid Id
        string Resource "contracts, invoices, sites"
        string Action "view, create, update, delete"
        bool AllowDataScope "can user only see own scope?"
        bool AllowFieldRestriction "can restrict fields?"
    }
    
    DataScopeRule {
        Guid Id
        Guid RoleId
        string Resource
        string ScopeType "own_site, own_site_children, all"
    }
```

#### Permission Structure

```csharp
// NEW: Granular Permission Definition
public class Permission
{
    public Guid Id { get; set; }
    public string Resource { get; set; }        // "contracts", "invoices", "sites"
    public string Action { get; set; }          // "view", "create", "update", "delete", "export"
    public string Scope { get; set; }           // "all", "own_site", "own_site_children"
    public string FieldRestrictions { get; set; } // JSON: ["contractValue", "vendorDetails"]
}

// NEW: Role Assignment with Site Scope
public class UserRoleAssignment
{
    public Guid UserId { get; set; }
    public Guid RoleId { get; set; }
    public Guid? SiteId { get; set; }           // null = global (for System Admin)
    public bool InheritToChildren { get; set; } // Role applies to child sites too?
    public DateTime? ExpiresAt { get; set; }    // Optional time-bound access
}
```

#### Permission Check Flow

```csharp
// NEW: Permission Evaluation Service
public async Task<PermissionResult> EvaluatePermission(
    Guid userId, 
    string resource, 
    string action, 
    Guid? targetSiteId = null
) {
    var user = await GetUserWithRoles(userId);
    
    // 1. Get all role assignments for user (with site scope)
    var assignments = user.RoleAssignments
        .Where(a => a.SiteId == null || // Global assignment
                    IsInSiteHierarchy(targetSiteId, a.SiteId, a.InheritToChildren));
    
    // 2. Check if any role grants the required permission
    foreach (var assignment in assignments) {
        var permission = assignment.Role.Permissions
            .FirstOrDefault(p => p.Resource == resource && p.Action == action);
        
        if (permission != null) {
            return new PermissionResult {
                Allowed = true,
                DataScope = permission.Scope,
                FieldRestrictions = permission.FieldRestrictions
            };
        }
    }
    
    return PermissionResult.Denied();
}
```

---

### 3.3 Data Isolation Implementation

#### Repository Filter Pattern

```csharp
// NEW: Base Repository with Automatic Scope Filtering
public class ScopedRepository<TEntity> : IRepository<TEntity> 
    where TEntity : class, ISiteScoped
{
    private readonly ICurrentUserService _currentUser;
    private readonly IPermissionService _permissions;
    
    public async Task<IEnumerable<TEntity>> GetAllAsync()
    {
        var scope = await _permissions.GetDataScope(_currentUser.UserId, typeof(TEntity).Name);
        
        return scope switch
        {
            "all" => await _dbSet.Where(x => !x.IsDeleted).ToListAsync(),
            "own_site" => await _dbSet
                .Where(x => !x.IsDeleted && x.SiteId == _currentUser.SiteId)
                .ToListAsync(),
            "own_site_children" => await GetWithDescendantSites(),
            _ => throw new UnauthorizedException()
        };
    }
    
    private async Task<IEnumerable<TEntity>> GetWithDescendantSites()
    {
        var siteIds = await _siteService.GetDescendantSiteIds(_currentUser.SiteId);
        siteIds.Add(_currentUser.SiteId);
        
        return await _dbSet
            .Where(x => !x.IsDeleted && siteIds.Contains(x.SiteId))
            .ToListAsync();
    }
}
```

---

### 3.4 Modular Clean Architecture

#### Proposed Module Structure (Bounded Contexts)

```
src/
├── Core/                           # Shared kernel
│   ├── Core.Domain/                # Base entities, interfaces
│   ├── Core.Application/           # Shared application services
│   └── Core.Infrastructure/        # Shared infrastructure
│
├── Modules/
│   ├── Identity/                   # IAM Module
│   │   ├── Identity.Domain/
│   │   ├── Identity.Application/
│   │   ├── Identity.Infrastructure/
│   │   └── Identity.API/
│   │
│   ├── Organization/               # Sites & Hierarchy
│   │   ├── Organization.Domain/
│   │   ├── Organization.Application/
│   │   └── Organization.Infrastructure/
│   │
│   ├── Contracts/                  # Contract Management
│   │   ├── Contracts.Domain/
│   │   ├── Contracts.Application/
│   │   └── Contracts.Infrastructure/
│   │
│   ├── Invoicing/                  # Invoice Processing
│   │   ├── Invoicing.Domain/
│   │   ├── Invoicing.Application/
│   │   └── Invoicing.Infrastructure/
│   │
│   ├── Inventory/                  # Product & Location
│   │   ├── Inventory.Domain/
│   │   ├── Inventory.Application/
│   │   └── Inventory.Infrastructure/
│   │
│   ├── Workflow/                   # Workflow Engine
│   │   ├── Workflow.Domain/
│   │   ├── Workflow.Application/
│   │   └── Workflow.Infrastructure/
│   │
│   └── Attachments/                # File Management
│       ├── Attachments.Domain/
│       ├── Attachments.Application/
│       └── Attachments.Infrastructure/
│
├── Gateway/                        # API Gateway
│   └── WebAPI/                     # Unified API entry point
│
└── Infrastructure/
    ├── EventBus/                   # MediatR or MassTransit
    ├── Caching/                    # Redis integration
    └── Persistence/                # Shared DB context
```

#### Module Communication

```mermaid
graph LR
    subgraph "Frontend"
        UI[React App]
    end
    
    subgraph "API Gateway"
        API[WebAPI]
    end
    
    subgraph "Modules"
        Identity[Identity Module]
        Org[Organization Module]
        Contracts[Contracts Module]
        Invoice[Invoicing Module]
        Inventory[Inventory Module]
    end
    
    subgraph "Shared"
        EventBus[Event Bus - MediatR]
        DB[(Database)]
    end
    
    UI --> API
    API --> Identity
    API --> Org
    API --> Contracts
    API --> Invoice
    API --> Inventory
    
    Identity --> EventBus
    Contracts --> EventBus
    Invoice --> EventBus
    Inventory --> EventBus
    
    Identity --> DB
    Org --> DB
    Contracts --> DB
```

---

### 3.5 Frontend Permission Enforcement

#### Permission Context

```typescript
// NEW: Permission Service with Action-Level Checking
interface PermissionContext {
  canView: (resource: string) => boolean;
  canCreate: (resource: string) => boolean;
  canUpdate: (resource: string, recordId?: string) => boolean;
  canDelete: (resource: string, recordId?: string) => boolean;
  getFieldRestrictions: (resource: string) => string[];
}

// Usage in components
const { canCreate, canUpdate, canDelete } = usePermissions();

getActions: (vm, t, handleDelete) => [
  { label: t("common.view"), onClick: (item) => router.push(`/contracts/${item.id}`) },
  canUpdate("contracts") && { label: t("common.edit"), onClick: vm.openEditModal },
  canDelete("contracts") && { label: t("common.delete"), onClick: handleDelete },
].filter(Boolean)
```

#### API Response with Permission Metadata

```typescript
// Backend returns available actions with each record
interface ContractDto {
  id: string;
  contractName: string;
  // ... other fields
  
  // Permission metadata
  _permissions: {
    canEdit: boolean;
    canDelete: boolean;
    canProcess: boolean;
    restrictedFields: string[];
  }
}
```

---

## Part 4: Implementation Roadmap

### Phase 1: Foundation (4-6 weeks)
1. Redesign Permission entities with proper FKs and scope
2. Implement PermissionService with action-level evaluation
3. Add SiteId to all entities requiring data isolation
4. Create ScopedRepository base class

### Phase 2: Identity Module (3-4 weeks)
1. Build hierarchical user management
2. Implement delegated administration
3. Add role assignment with site scope
4. Create user creation flow with parent-child respect

### Phase 3: Data Isolation (4-5 weeks)
1. Retrofit all services with CurrentUser injection
2. Implement data scope filtering
3. Add authorization checks to all mutations
4. Test multi-tenant data isolation

### Phase 4: Frontend Permissions (2-3 weeks)
1. Build PermissionContext provider
2. Add action-level permission checks to all views
3. Implement conditional button rendering
4. Add field-level restrictions

### Phase 5: Modularization (6-8 weeks)
1. Split into bounded contexts
2. Implement event bus for cross-module communication
3. Define module APIs
4. Create module-specific databases (optional)

---

## Part 5: Decision Points for User

> [!IMPORTANT]
> The following decisions require your input before proceeding:

1. **Rebuild vs Refactor**: Given the critical gaps, do you prefer:
   - A) Incremental refactoring (less risky, slower)
   - B) Rebuild identity/permission module from scratch (faster, more risk)

2. **Multi-Tenant Data**: How should data isolation work?
   - A) All data in one database with row-level filtering
   - B) Schema-per-tenant (more isolation)
   - C) Database-per-tenant (maximum isolation)

3. **Permission Granularity**: How granular should permissions be?
   - A) Resource + Action (e.g., "contracts.create")
   - B) Resource + Action + Scope (e.g., "contracts.create.own_site")
   - C) Resource + Action + Scope + Fields (e.g., "contracts.create.own_site.exclude:value")

4. **Module Priority**: Which modules should be refactored first?
   - A) Identity & Organization (foundation for everything)
   - B) Current business modules (Contracts, Invoices)
   - C) Both in parallel (requires more resources)

5. **Breaking Changes**: Are you willing to have frontend/backend API changes?
   - A) Yes, we can update frontend alongside backend
   - B) No, need backward compatibility

---

## Conclusion

The current system has a **solid foundation** with Clean Architecture, good entity design, and a working workflow engine. However, for enterprise ERP scale, **critical gaps in multi-tenancy, permissions, and data isolation must be addressed**.

The proposed architecture provides:
- ✅ Hierarchical multi-tenant isolation
- ✅ Dynamic, granular permissions (view/create/update/delete per resource per scope)
- ✅ Modular structure ready for microservices
- ✅ Delegated administration at every level
- ✅ Frontend permission enforcement
- ✅ Audit trail for compliance

**Recommendation**: Start with Phase 1 (Foundation) and Phase 2 (Identity Module) as these unlock all other improvements.
