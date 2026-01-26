# Backend Implementation Plan

> **Objective**: Transform backend into enterprise-grade multi-tenant ERP  
> **Timeline**: 8-12 weeks  
> **Priority**: Security → Core Business → Enhancement

---

## Phase 1: Permission System Redesign (Weeks 1-2)

### 1.1 Create New Permission Entities

#### Step 1: Enhanced Permission Entity

```csharp
// NEW FILE: Domain/Entities/Authentication/Permission.cs (REPLACE)
public class Permission : BaseEntity<Guid>
{
    public string Resource { get; set; }      // "contracts", "invoices", "sites"
    public string Action { get; set; }        // "view", "create", "update", "delete"
    public string? Scope { get; set; }        // "all", "own_site", "own_site_children"
    public string? Description { get; set; }
    
    // Composite unique key
    public string PermissionCode => $"{Resource}.{Action}";
    
    // Navigation
    public ICollection<RolePermission> RolePermissions { get; set; }
}
```

#### Step 2: Role Enhancement

```csharp
// MODIFY: Domain/Entities/Authentication/Role.cs
public class Role : AuditEntity<Guid>
{
    public string RoleName { get; set; }
    public string RoleDescription { get; set; }
    public string RoleCode { get; set; }
    
    // NEW: Scope limitation
    public Guid? SiteId { get; set; }          // null = global role (system admin only)
    [ForeignKey("SiteId")]
    public Site? Site { get; set; }
    
    // NEW: Indicates if this is a system-level role
    public bool IsSystemRole { get; set; }
    
    public ICollection<AdminRole> AdminRole { get; set; }
    public ICollection<RolePermission> RolePermissions { get; set; }  // NEW
}
```

#### Step 3: Role-Permission Junction

```csharp
// NEW FILE: Domain/Entities/Authentication/RolePermission.cs
public class RolePermission : BaseEntity<Guid>
{
    public Guid RoleId { get; set; }
    [ForeignKey("RoleId")]
    public Role Role { get; set; }
    
    public Guid PermissionId { get; set; }
    [ForeignKey("PermissionId")]
    public Permission Permission { get; set; }
    
    // Scope override for this specific grant
    public string? ScopeOverride { get; set; }  // Can restrict scope per role
}
```

#### Step 4: Enhanced AdminRole (Scoped Assignment)

```csharp
// MODIFY: Domain/Entities/References/AdminRole.cs
public class AdminRole : AuditEntity<Guid>
{
    public Guid AdminId { get; set; }
    [ForeignKey("AdminId")]
    public Admin Admin { get; set; }
    
    public Guid RoleId { get; set; }
    [ForeignKey("RoleId")]
    public Role Role { get; set; }
    
    // NEW: Scope of this assignment
    public Guid? SiteId { get; set; }          // Site this role applies to
    [ForeignKey("SiteId")]
    public Site? Site { get; set; }
    
    public bool InheritToChildren { get; set; } // Apply to child sites too
    public DateTime? ExpiresAt { get; set; }   // Optional expiration
}
```

### 1.2 Create Permission Service

```csharp
// NEW FILE: Application/Services Interfaces/IPermissionService.cs
public interface IPermissionService
{
    Task<bool> HasPermissionAsync(Guid userId, string resource, string action);
    Task<PermissionResult> CheckPermissionAsync(Guid userId, string resource, string action, Guid? targetSiteId = null);
    Task<List<string>> GetUserPermissionsAsync(Guid userId);
    Task<string> GetDataScopeAsync(Guid userId, string resource);
    Task<List<string>> GetRestrictedFieldsAsync(Guid userId, string resource);
}

public class PermissionResult
{
    public bool Allowed { get; set; }
    public string Scope { get; set; }  // "all", "own_site", "own_site_children"
    public List<string> RestrictedFields { get; set; }
    public string? DenialReason { get; set; }
}
```

```csharp
// NEW FILE: Infrastructure/Services/PermissionService/PermissionService.cs
public class PermissionService : IPermissionService
{
    private readonly ApplicationDBContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly ISiteHierarchyService _siteHierarchy;
    private readonly IMemoryCache _cache;
    
    public async Task<bool> HasPermissionAsync(Guid userId, string resource, string action)
    {
        var cacheKey = $"perms:{userId}:{resource}.{action}";
        
        if (_cache.TryGetValue(cacheKey, out bool hasPermission))
            return hasPermission;
        
        // Get user's roles (considering site scope)
        var userRoles = await _context.AdminRole
            .Include(ar => ar.Role)
            .ThenInclude(r => r.RolePermissions)
            .ThenInclude(rp => rp.Permission)
            .Where(ar => ar.AdminId == userId)
            .Where(ar => ar.ExpiresAt == null || ar.ExpiresAt > DateTime.UtcNow)
            .ToListAsync();
        
        var permissionCode = $"{resource}.{action}";
        
        hasPermission = userRoles.Any(ar => 
            ar.Role.RolePermissions.Any(rp => 
                rp.Permission.PermissionCode == permissionCode));
        
        _cache.Set(cacheKey, hasPermission, TimeSpan.FromMinutes(5));
        
        return hasPermission;
    }
    
    public async Task<PermissionResult> CheckPermissionAsync(
        Guid userId, 
        string resource, 
        string action, 
        Guid? targetSiteId = null)
    {
        var hasPermission = await HasPermissionAsync(userId, resource, action);
        
        if (!hasPermission)
        {
            return new PermissionResult
            {
                Allowed = false,
                DenialReason = $"User does not have {resource}.{action} permission"
            };
        }
        
        var scope = await GetDataScopeAsync(userId, resource);
        
        // If action is on a specific entity, check scope
        if (targetSiteId.HasValue && scope != "all")
        {
            var accessibleSites = await _siteHierarchy.GetAccessibleSiteIdsAsync(
                _currentUser.SiteId, 
                scope == "own_site_children"
            );
            
            if (!accessibleSites.Contains(targetSiteId.Value))
            {
                return new PermissionResult
                {
                    Allowed = false,
                    DenialReason = "Entity is outside your accessible scope"
                };
            }
        }
        
        return new PermissionResult
        {
            Allowed = true,
            Scope = scope,
            RestrictedFields = await GetRestrictedFieldsAsync(userId, resource)
        };
    }
    
    public async Task<List<string>> GetUserPermissionsAsync(Guid userId)
    {
        var userRoles = await _context.AdminRole
            .Include(ar => ar.Role)
            .ThenInclude(r => r.RolePermissions)
            .ThenInclude(rp => rp.Permission)
            .Where(ar => ar.AdminId == userId)
            .Where(ar => ar.ExpiresAt == null || ar.ExpiresAt > DateTime.UtcNow)
            .ToListAsync();
        
        return userRoles
            .SelectMany(ar => ar.Role.RolePermissions)
            .Select(rp => rp.Permission.PermissionCode)
            .Distinct()
            .ToList();
    }
}
```

### 1.3 Create Site Hierarchy Service

```csharp
// NEW FILE: Infrastructure/Services/SiteHierarchyService.cs
public interface ISiteHierarchyService
{
    Task<List<Guid>> GetAccessibleSiteIdsAsync(Guid userSiteId, bool includeChildren);
    Task<List<Guid>> GetDescendantSiteIdsAsync(Guid siteId);
    Task<bool> IsDescendantOfAsync(Guid siteId, Guid potentialAncestorId);
}

public class SiteHierarchyService : ISiteHierarchyService
{
    private readonly ApplicationDBContext _context;
    private readonly IMemoryCache _cache;
    
    public async Task<List<Guid>> GetAccessibleSiteIdsAsync(Guid userSiteId, bool includeChildren)
    {
        var sites = new List<Guid> { userSiteId };
        
        if (includeChildren)
        {
            var descendants = await GetDescendantSiteIdsAsync(userSiteId);
            sites.AddRange(descendants);
        }
        
        return sites;
    }
    
    public async Task<List<Guid>> GetDescendantSiteIdsAsync(Guid siteId)
    {
        var cacheKey = $"site:descendants:{siteId}";
        
        if (_cache.TryGetValue(cacheKey, out List<Guid> descendants))
            return descendants;
        
        descendants = new List<Guid>();
        await CollectDescendantsRecursive(siteId, descendants);
        
        _cache.Set(cacheKey, descendants, TimeSpan.FromMinutes(30));
        
        return descendants;
    }
    
    private async Task CollectDescendantsRecursive(Guid parentId, List<Guid> result)
    {
        var children = await _context.Site
            .Where(s => s.ParentSiteId == parentId && !s.IsDeleted)
            .Select(s => s.Id)
            .ToListAsync();
        
        foreach (var childId in children)
        {
            result.Add(childId);
            await CollectDescendantsRecursive(childId, result);
        }
    }
}
```

### 1.4 Create Permission Authorization Attribute

```csharp
// NEW FILE: WebAPI/Attributes/PermissionRequiredAttribute.cs
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public class PermissionRequiredAttribute : TypeFilterAttribute
{
    public PermissionRequiredAttribute(string resource, string action) 
        : base(typeof(PermissionRequiredFilter))
    {
        Arguments = new object[] { resource, action };
    }
}

public class PermissionRequiredFilter : IAsyncAuthorizationFilter
{
    private readonly string _resource;
    private readonly string _action;
    private readonly IPermissionService _permissionService;
    private readonly ICurrentUserService _currentUser;
    
    public PermissionRequiredFilter(
        string resource, 
        string action,
        IPermissionService permissionService,
        ICurrentUserService currentUser)
    {
        _resource = resource;
        _action = action;
        _permissionService = permissionService;
        _currentUser = currentUser;
    }
    
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (!context.HttpContext.User.Identity.IsAuthenticated)
        {
            context.Result = new UnauthorizedResult();
            return;
        }
        
        var hasPermission = await _permissionService.HasPermissionAsync(
            _currentUser.UserId, 
            _resource, 
            _action
        );
        
        if (!hasPermission)
        {
            context.Result = new ObjectResult(new ApiResponse<object>(
                403, 
                $"You don't have permission to {_action} {_resource}",
                null,
                null,
                null
            ))
            {
                StatusCode = 403
            };
        }
    }
}
```

---

## Phase 2: Service Layer Refactoring (Weeks 3-5)

### 2.1 Create Base Scoped Service

```csharp
// NEW FILE: Infrastructure/Services/BaseScopedService.cs
public abstract class BaseScopedService<TEntity, TKey> 
    where TEntity : class, ISiteScoped
{
    protected readonly IBaseRepository<TKey, TEntity> _repository;
    protected readonly IMapper _mapper;
    protected readonly ICurrentUserService _currentUser;
    protected readonly IPermissionService _permissions;
    protected readonly ISiteHierarchyService _siteHierarchy;
    
    protected abstract string ResourceName { get; }
    
    protected async Task<List<Guid>> GetAccessibleSiteIdsAsync()
    {
        var scope = await _permissions.GetDataScopeAsync(_currentUser.UserId, ResourceName);
        
        return scope switch
        {
            "all" => null,  // null means no filtering
            "own_site" => new List<Guid> { _currentUser.SiteId },
            "own_site_children" => await _siteHierarchy.GetAccessibleSiteIdsAsync(
                _currentUser.SiteId, true),
            _ => new List<Guid> { _currentUser.SiteId }
        };
    }
    
    protected async Task ValidateSiteAccessAsync(Guid targetSiteId, string action)
    {
        var result = await _permissions.CheckPermissionAsync(
            _currentUser.UserId,
            ResourceName,
            action,
            targetSiteId
        );
        
        if (!result.Allowed)
        {
            throw new ForbiddenException(result.DenialReason);
        }
    }
}
```

### 2.2 Refactor ContractService (P0)

```csharp
// MODIFY: Infrastructure/Services/ContractService/ContractService.cs
public class ContractService : IContractService
{
    private readonly IBaseRepository<Guid, Contract> _repository;
    private readonly IMapper _mapper;
    private readonly ICurrentUserService _currentUser;           // NEW
    private readonly IPermissionService _permissions;            // NEW
    private readonly ISiteHierarchyService _siteHierarchy;       // NEW
    
    public ContractService(
        IBaseRepository<Guid, Contract> repository, 
        IMapper mapper,
        ICurrentUserService currentUser,                          // NEW
        IPermissionService permissions,                           // NEW
        ISiteHierarchyService siteHierarchy)                      // NEW
    {
        _repository = repository;
        _mapper = mapper;
        _currentUser = currentUser;
        _permissions = permissions;
        _siteHierarchy = siteHierarchy;
    }
    
    public async Task<ApiResponse<IEnumerable<ContractDto>>> GetAll(
        PaginationRequest paginationRequest, 
        string? PageSearch)
    {
        try
        {
            // NEW: Get data scope for current user
            var scope = await _permissions.GetDataScopeAsync(_currentUser.UserId, "contracts");
            List<Guid>? accessibleSiteIds = null;
            
            if (scope != "all")
            {
                accessibleSiteIds = await _siteHierarchy.GetAccessibleSiteIdsAsync(
                    _currentUser.SiteId, 
                    scope == "own_site_children"
                );
            }
            
            // NEW: Apply site filter
            Expression<Func<Contract, bool>> filter = scope == "all"
                ? x => x.IsDeleted == false
                : x => x.IsDeleted == false && accessibleSiteIds.Contains(x.BenefitSiteId);
            
            var Contracts = await _repository.GetAllAsyncOldVersion(
                filter,
                ["Vendor", "BenefitSite", "Nationality", "FormTypeStatus.FormStatus", "FormType"],
                paginationRequest.PageNumber, 
                paginationRequest.PageSize, 
                PageSearch
            );
            
            var ContractsDto = Contracts.Item1
                .Select(item => _mapper.Map<ContractDto>(item))
                .OrderBy(x => x.CreatedTimestamp)
                .ToList();
                
            return new ApiResponse<IEnumerable<ContractDto>>(
                200, "Data retrieved successfully", ContractsDto, null, Contracts.Item2);
        }
        catch (Exception ex)
        {
            return new ApiResponse<IEnumerable<ContractDto>>(
                500, "An error occurred", [], [ex.Message], null);
        }
    }
    
    public async Task<ApiResponse<ContractDto>> AddContract(ContractPostDto dto)
    {
        try
        {
            // NEW: Validate user can create contracts for this site
            await ValidateSiteAccess(dto.BenefitSiteId, "create");
            
            var Contract = _mapper.Map<Contract>(dto);
            await _repository.AddAsync(Contract);
            
            var createdContract = await _repository.GetByIdAsync(Contract.Id, [...]);
            return new ApiResponse<ContractDto>(
                201, "Contract inserted successfully", 
                _mapper.Map<ContractDto>(createdContract), null, null);
        }
        catch (ForbiddenException ex)
        {
            return new ApiResponse<ContractDto>(403, ex.Message, null, null, null);
        }
        catch (Exception ex)
        {
            return new ApiResponse<ContractDto>(500, "An error occurred", null, [ex.Message], null);
        }
    }
    
    private async Task ValidateSiteAccess(Guid targetSiteId, string action)
    {
        var result = await _permissions.CheckPermissionAsync(
            _currentUser.UserId,
            "contracts",
            action,
            targetSiteId
        );
        
        if (!result.Allowed)
        {
            throw new ForbiddenException(result.DenialReason);
        }
    }
}
```

### 2.3 Service Refactoring Order

| Priority | Service | Estimated Hours |
|----------|---------|-----------------|
| P0 | AdminService | 8 |
| P0 | RoleService | 4 |
| P0 | ContractService | 4 |
| P0 | InvoiceService | 4 |
| P0 | InvoiceItemService | 6 |
| P1 | VendorService | 2 |
| P1 | SiteService | 4 |
| P1 | ProductService | 3 |
| P1 | InvoiceItemDeliveryService | 6 |
| P1 | SiteProductLocationService | 4 |
| P2 | MilitaryPersonService | 2 |
| P2 | CivilianService | 2 |
| P2 | WarehouseLocationService | 3 |
| P2 | All remaining services | 16 |

---

## Phase 3: Controller Updates (Week 5-6)

### 3.1 Update ContractController

```csharp
// MODIFY: WebAPI/Controllers/ContractController/ContractController.cs
[Authorize]
[Route("api/[controller]")]
[ApiController]
public class ContractController : ControllerBase
{
    private readonly IContractService _ContractService;

    public ContractController(IContractService ContractService)
    {
        _ContractService = ContractService;
    }

    [HttpGet]
    [PermissionRequired("contracts", "view")]  // NEW
    [SwaggerOperation(Summary = "Retrieves all contracts with pagination")]
    public async Task<IActionResult> GetContract([FromQuery] PaginationRequest paginationRequest, string? PageSearch)
    {
        var response = await _ContractService.GetAll(paginationRequest, PageSearch);
        return StatusCode(response.StatusCode, response);
    }

    [HttpPost]
    [PermissionRequired("contracts", "create")]  // NEW
    [SwaggerOperation(Summary = "Add a new contract")]
    public async Task<IActionResult> AddContract([FromBody] ContractPostDto dto)
    {
        var response = await _ContractService.AddContract(dto);
        return StatusCode(response.StatusCode, response);
    }

    [HttpPut("{id}")]
    [PermissionRequired("contracts", "update")]  // NEW
    [SwaggerOperation(Summary = "Update an existing contract")]
    public async Task<IActionResult> UpdateContract(Guid id, [FromBody] ContractPutDto dto)
    {
        var response = await _ContractService.UpdateContract(dto);
        return StatusCode(response.StatusCode, response);
    }

    [HttpDelete("{id}")]
    [PermissionRequired("contracts", "delete")]  // NEW
    [SwaggerOperation(Summary = "Delete a contract")]
    public async Task<IActionResult> DeleteContract(Guid id)
    {
        var response = await _ContractService.DeleteContract(id);
        return StatusCode(response.StatusCode, response);
    }
}
```

---

## Phase 4: Audit System Enhancement (Week 6-7)

### 4.1 Enhanced AuditLog Entity

```csharp
// MODIFY: Domain/Entities/Common/AuditLog.cs
public class AuditLog : BaseEntity<Guid>
{
    // WHO
    public Guid UserId { get; set; }
    public string? UserName { get; set; }              // NEW
    
    // WHAT
    public string EntityType { get; set; }
    public string EntityId { get; set; }
    public string Action { get; set; }
    
    // WHERE (Tenant Context)
    public Guid? SiteId { get; set; }                  // NEW
    public string? SiteName { get; set; }              // NEW
    public Guid? AffectedEntitySiteId { get; set; }    // NEW
    
    // WHEN
    public DateTime Timestamp { get; set; }
    
    // HOW
    public string? Endpoint { get; set; }              // NEW
    public string? HttpMethod { get; set; }            // NEW
    public string? IpAddress { get; set; }             // NEW
    public string? UserAgent { get; set; }             // NEW
    public Guid? RequestId { get; set; }               // NEW
    
    // CHANGES
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public string? ChangedColumns { get; set; }
    
    // BUSINESS CONTEXT
    public string? Reason { get; set; }                // NEW
    public bool IsSuccessful { get; set; }             // NEW
    public string? ErrorMessage { get; set; }          // NEW
}
```

### 4.2 Audit Middleware

```csharp
// NEW FILE: WebAPI/Middlewares/AuditMiddleware.cs
public class AuditMiddleware
{
    private readonly RequestDelegate _next;
    
    public async Task InvokeAsync(HttpContext context, IAuditContextAccessor auditContext)
    {
        auditContext.Current = new AuditContext
        {
            RequestId = Guid.NewGuid(),
            Endpoint = context.Request.Path,
            HttpMethod = context.Request.Method,
            IpAddress = context.Connection.RemoteIpAddress?.ToString(),
            UserAgent = context.Request.Headers.UserAgent.ToString(),
            Timestamp = DateTime.UtcNow
        };
        
        await _next(context);
    }
}
```

---

## Phase 5: Database Migrations (Throughout)

### 5.1 Migration Script Outline

```sql
-- Migration 1: Add new permission tables
CREATE TABLE Permissions (
    Id UNIQUEIDENTIFIER PRIMARY KEY,
    Resource NVARCHAR(100) NOT NULL,
    Action NVARCHAR(50) NOT NULL,
    Scope NVARCHAR(50),
    Description NVARCHAR(500)
);

CREATE TABLE RolePermissions (
    Id UNIQUEIDENTIFIER PRIMARY KEY,
    RoleId UNIQUEIDENTIFIER REFERENCES Roles(Id),
    PermissionId UNIQUEIDENTIFIER REFERENCES Permissions(Id),
    ScopeOverride NVARCHAR(50)
);

-- Migration 2: Add SiteId to Role
ALTER TABLE Roles ADD SiteId UNIQUEIDENTIFIER REFERENCES Site(Id);
ALTER TABLE Roles ADD IsSystemRole BIT DEFAULT 0;

-- Migration 3: Add scope to AdminRole
ALTER TABLE AdminRole ADD SiteId UNIQUEIDENTIFIER REFERENCES Site(Id);
ALTER TABLE AdminRole ADD InheritToChildren BIT DEFAULT 0;
ALTER TABLE AdminRole ADD ExpiresAt DATETIME;

-- Migration 4: Enhance AuditLog
ALTER TABLE AuditLogs ADD UserName NVARCHAR(200);
ALTER TABLE AuditLogs ADD SiteId UNIQUEIDENTIFIER;
ALTER TABLE AuditLogs ADD SiteName NVARCHAR(200);
ALTER TABLE AuditLogs ADD Endpoint NVARCHAR(500);
ALTER TABLE AuditLogs ADD HttpMethod NVARCHAR(10);
ALTER TABLE AuditLogs ADD IpAddress NVARCHAR(50);
ALTER TABLE AuditLogs ADD UserAgent NVARCHAR(1000);
ALTER TABLE AuditLogs ADD RequestId UNIQUEIDENTIFIER;
ALTER TABLE AuditLogs ADD Reason NVARCHAR(1000);
ALTER TABLE AuditLogs ADD IsSuccessful BIT DEFAULT 1;
ALTER TABLE AuditLogs ADD ErrorMessage NVARCHAR(2000);
```

---

## Verification Plan

### Automated Tests

```bash
# Run all unit tests
dotnet test --filter Category=Unit

# Run integration tests
dotnet test --filter Category=Integration

# Run permission-specific tests
dotnet test --filter FullyQualifiedName~Permission
```

### Manual Verification

1. **Permission Enforcement**
   - Login as user without contracts.create permission
   - Attempt POST /api/contracts → Should get 403
   - Attempt GET /api/contracts → Should get filtered data

2. **Data Scope Filtering**
   - Login as Site A admin
   - GET /api/contracts → Should only see Site A + children contracts
   - POST contract for Site B → Should get 403

3. **Audit Logging**
   - Perform CRUD operations
   - Check AuditLogs table for new columns (SiteId, IpAddress, etc.)

---

## Success Metrics

| Metric | Target | Verification |
|--------|--------|--------------|
| All services inject CurrentUser | 100% | Code review |
| All controllers use PermissionRequired | 100% | Code review |
| AuditLog has SiteId | 100% of new logs | DB query |
| 403 returned for unauthorized | 100% | API tests |
| Data filtering works | 100% | Integration tests |
