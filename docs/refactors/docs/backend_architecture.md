# Backend Architecture Documentation

> Complete analysis of current architecture vs ideal SOLID/Clean Architecture for enterprise ERP

---

## Part 1: Current Architecture Analysis

### 1.1 Current Project Structure

```
Contract-Management-System-Backend/
├── Domain/                           
│   ├── Entities/                     # 49 entities - ALL in flat folders
│   │   ├── Authentication/           # Mixed auth + business entities
│   │   ├── Common/                   # Base entities
│   │   └── References/               # Business entities (60+ files)
│   ├── Interfaces/                   # Only 8 generic interfaces
│   ├── Constants/
│   ├── Enums/
│   └── Exceptions/
│
├── Application/
│   ├── DTOs/                         # 152 DTOs - ALL in flat folders
│   │   ├── ContractsDto/             # 3-4 files each (Post, Put, Get)
│   │   ├── AdminDto/
│   │   └── ... (50+ folders)
│   ├── Services Interfaces/          # 45 service interfaces
│   │   ├── ContractService/          # Only IContractService.cs in folder
│   │   ├── InvoiceService/
│   │   └── ... (33 folders)
│   └── Mapping/                      # Only 2 mapping profiles
│
├── Infrastructure/
│   ├── Context/                      # DbContext + Seeders
│   ├── Services/                     # 49 implementations - FLAT
│   │   ├── ContractService/          # ContractService.cs only
│   │   ├── InvoiceService/
│   │   └── ... (34 folders)
│   ├── Repositories/                 # Generic repos only
│   └── Authentication/
│
└── WebAPI/
    ├── Controllers/                  # 32 controllers - FLAT
    └── Middlewares/
```

### 1.2 SOLID Violations Analysis

| Principle | Violation | Current Evidence |
|-----------|-----------|-----------------|
| **S** Single Responsibility | ❌ Violated | [ProcessService.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Infrastructure/Services/ProcessService.cs) is 524 lines handling 4 different workflows |
| **O** Open/Closed | ❌ Violated | Adding new entity requires touching multiple files |
| **L** Liskov Substitution | ⚠️ Partial | Generic repositories work, but services don't |
| **I** Interface Segregation | ❌ Violated | [IBaseRepository](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Domain/Interfaces/IBaseRepository.cs#12-80) has 20+ methods, most unused |
| **D** Dependency Inversion | ⚠️ Partial | Services have interfaces, but no module abstraction |

### 1.3 Specific Issues

#### Issue 1: No Module/Bounded Context Separation

```
❌ CURRENT: All entities in Domain/Entities/References/
   - Contract.cs
   - Invoice.cs  
   - Product.cs
   - Vendor.cs
   - Site.cs
   - MilitaryPerson.cs  // Different domain!
   - Civilian.cs        // Different domain!
   
✅ SHOULD BE: Separated by bounded context
   - Contracts/ (Contract, ContractItem)
   - Invoicing/ (Invoice, InvoiceItem, InvoiceItemDelivery)
   - Inventory/ (Product, Category, WarehouseLocation)
   - Organization/ (Site, Vendor, ExternalOrganization)
   - HR/ (MilitaryPerson, Civilian, Rank)
```

#### Issue 2: Implementation Leaks to Application Layer

```csharp
// ❌ CURRENT: Application layer knows about Infrastructure
// Application/Services Interfaces/IContractService.cs
public interface IContractService
{
    Task<ApiResponse<IEnumerable<ContractDto>>> GetAll(...);
}
// ApiResponse is an Infrastructure concern, not Application!

// ✅ SHOULD BE: Pure Application contracts
public interface IContractService
{
    Task<PagedResult<ContractDto>> GetAllAsync(GetContractsQuery query);
}
```

#### Issue 3: God Service Anti-Pattern

```csharp
// ❌ CURRENT: ProcessService.cs handles everything
public class ProcessService
{
    public async Task<Guid?> ContProcess(...) { ... }     // 100 lines
    public async Task<Guid?> InvProcess(...) { ... }      // 150 lines
    public async Task<Guid?> InvItProcess(...) { ... }    // 100 lines
    public async Task<Guid?> InvItDlvrProcess(...) { ... }// 100 lines
}

// ✅ SHOULD BE: Separate command handlers
public class ProcessContractCommandHandler : IRequestHandler<ProcessContractCommand>
public class ProcessInvoiceCommandHandler : IRequestHandler<ProcessInvoiceCommand>
```

#### Issue 4: Interface/Implementation Not Separated by File

```
❌ CURRENT: Mixed organization
Application/Services Interfaces/
├── ContractService/
│   └── IContractService.cs       # Just interface
Infrastructure/Services/
├── ContractService/
│   └── ContractService.cs        # Implementation

✅ SHOULD BE: Clean module structure
Modules/Contracts/
├── Domain/
│   └── Entities/Contract.cs
├── Application/
│   ├── Interfaces/IContractRepository.cs
│   ├── Interfaces/IContractService.cs
│   └── Services/ContractService.cs    # Implementation HERE
└── Infrastructure/
    └── Repositories/ContractRepository.cs
```

---

## Part 2: Ideal Backend Architecture

### 2.1 Modular Clean Architecture

```mermaid
graph TB
    subgraph "API Layer"
        API[WebAPI - Controllers]
    end
    
    subgraph "Modules"
        subgraph "Identity Module"
            ID_API[Identity.API]
            ID_APP[Identity.Application]
            ID_DOM[Identity.Domain]
            ID_INF[Identity.Infrastructure]
        end
        
        subgraph "Contracts Module"
            CT_API[Contracts.API]
            CT_APP[Contracts.Application]
            CT_DOM[Contracts.Domain]
            CT_INF[Contracts.Infrastructure]
        end
        
        subgraph "Invoicing Module"
            IV_API[Invoicing.API]
            IV_APP[Invoicing.Application]
            IV_DOM[Invoicing.Domain]
            IV_INF[Invoicing.Infrastructure]
        end
    end
    
    subgraph "Shared Kernel"
        CORE[Core.Domain]
        SHARED[Shared.Infrastructure]
    end
    
    API --> ID_API
    API --> CT_API
    API --> IV_API
    
    ID_APP --> ID_DOM
    ID_INF --> ID_APP
    
    CT_APP --> CT_DOM
    CT_INF --> CT_APP
    CT_DOM --> CORE
    
    IV_APP --> IV_DOM
    IV_INF --> IV_APP
    IV_DOM --> CORE
```

### 2.2 Ideal Folder Structure

```
src/
├── Core/                                 # Shared Kernel
│   ├── Core.Domain/
│   │   ├── Entities/
│   │   │   └── BaseEntity.cs
│   │   │   └── AuditEntity.cs
│   │   ├── Interfaces/
│   │   │   └── IRepository.cs
│   │   │   └── IUnitOfWork.cs
│   │   ├── ValueObjects/
│   │   │   └── Money.cs
│   │   │   └── DateRange.cs
│   │   └── Events/
│   │       └── IDomainEvent.cs
│   │
│   ├── Core.Application/
│   │   ├── Abstractions/
│   │   │   └── ICurrentUser.cs
│   │   │   └── IEventBus.cs
│   │   ├── Behaviors/
│   │   │   └── ValidationBehavior.cs
│   │   │   └── LoggingBehavior.cs
│   │   └── Common/
│   │       └── PagedResult.cs
│   │       └── Result.cs
│   │
│   └── Core.Infrastructure/
│       ├── Persistence/
│       │   └── BaseRepository.cs
│       ├── EventBus/
│       │   └── MediatREventBus.cs
│       └── Caching/
│           └── MemoryCacheService.cs
│
├── Modules/                              # Bounded Contexts
│   │
│   ├── Identity/                         # Identity Module
│   │   ├── Identity.Domain/
│   │   │   ├── Entities/
│   │   │   │   ├── User.cs
│   │   │   │   ├── Admin.cs
│   │   │   │   ├── Role.cs
│   │   │   │   └── Permission.cs
│   │   │   ├── Interfaces/
│   │   │   │   ├── IUserRepository.cs
│   │   │   │   └── IRoleRepository.cs
│   │   │   ├── ValueObjects/
│   │   │   │   └── Email.cs
│   │   │   └── Events/
│   │   │       └── UserCreatedEvent.cs
│   │   │
│   │   ├── Identity.Application/
│   │   │   ├── Commands/
│   │   │   │   ├── CreateUser/
│   │   │   │   │   ├── CreateUserCommand.cs
│   │   │   │   │   ├── CreateUserCommandHandler.cs
│   │   │   │   │   └── CreateUserCommandValidator.cs
│   │   │   │   └── Login/
│   │   │   │       ├── LoginCommand.cs
│   │   │   │       └── LoginCommandHandler.cs
│   │   │   ├── Queries/
│   │   │   │   ├── GetUsers/
│   │   │   │   │   ├── GetUsersQuery.cs
│   │   │   │   │   ├── GetUsersQueryHandler.cs
│   │   │   │   │   └── UserDto.cs
│   │   │   │   └── GetUserById/
│   │   │   │       └── ...
│   │   │   ├── Interfaces/
│   │   │   │   ├── IAuthService.cs
│   │   │   │   ├── ITokenService.cs
│   │   │   │   └── IPermissionService.cs
│   │   │   ├── Services/
│   │   │   │   ├── AuthService.cs
│   │   │   │   ├── TokenService.cs
│   │   │   │   └── PermissionService.cs
│   │   │   └── Mappings/
│   │   │       └── IdentityMappingProfile.cs
│   │   │
│   │   ├── Identity.Infrastructure/
│   │   │   ├── Persistence/
│   │   │   │   ├── IdentityDbContext.cs
│   │   │   │   ├── Repositories/
│   │   │   │   │   ├── UserRepository.cs
│   │   │   │   │   └── RoleRepository.cs
│   │   │   │   └── Configurations/
│   │   │   │       └── UserConfiguration.cs
│   │   │   └── Services/
│   │   │       └── JwtTokenGenerator.cs
│   │   │
│   │   ├── Identity.API/
│   │   │   └── Controllers/
│   │   │       ├── AuthController.cs
│   │   │       ├── UsersController.cs
│   │   │       └── RolesController.cs
│   │   │
│   │   └── Identity.Module.cs            # Module registration
│   │
│   ├── Organization/                      # Sites, Vendors
│   │   ├── Organization.Domain/
│   │   │   ├── Entities/
│   │   │   │   ├── Site.cs
│   │   │   │   ├── Vendor.cs
│   │   │   │   └── ExternalOrganization.cs
│   │   │   └── Interfaces/
│   │   │       ├── ISiteRepository.cs
│   │   │       └── ISiteHierarchyService.cs
│   │   ├── Organization.Application/
│   │   ├── Organization.Infrastructure/
│   │   ├── Organization.API/
│   │   └── Organization.Module.cs
│   │
│   ├── Contracts/                         # Contract Management
│   │   ├── Contracts.Domain/
│   │   │   ├── Entities/
│   │   │   │   ├── Contract.cs
│   │   │   │   └── ContractItem.cs
│   │   │   ├── Interfaces/
│   │   │   │   └── IContractRepository.cs
│   │   │   ├── Services/                  # Domain Services
│   │   │   │   └── ContractNumberGenerator.cs
│   │   │   └── Events/
│   │   │       ├── ContractCreatedEvent.cs
│   │   │       └── ContractProcessedEvent.cs
│   │   ├── Contracts.Application/
│   │   │   ├── Commands/
│   │   │   │   ├── CreateContract/
│   │   │   │   ├── UpdateContract/
│   │   │   │   └── ProcessContract/
│   │   │   ├── Queries/
│   │   │   │   ├── GetContracts/
│   │   │   │   └── GetContractById/
│   │   │   └── IntegrationEvents/
│   │   │       └── ContractProcessedIntegrationEvent.cs
│   │   ├── Contracts.Infrastructure/
│   │   └── Contracts.Module.cs
│   │
│   ├── Invoicing/                         # Invoice Processing
│   │   ├── Invoicing.Domain/
│   │   │   ├── Entities/
│   │   │   │   ├── Invoice.cs
│   │   │   │   ├── InvoiceItem.cs
│   │   │   │   ├── InvoiceItemDelivery.cs
│   │   │   │   └── InvoiceSubItem.cs
│   │   │   └── ...
│   │   └── ...
│   │
│   ├── Inventory/                         # Products & Locations
│   │   ├── Inventory.Domain/
│   │   │   ├── Entities/
│   │   │   │   ├── Product.cs
│   │   │   │   ├── Category.cs
│   │   │   │   ├── WarehouseLocation.cs
│   │   │   │   └── SiteProductLocation.cs
│   │   │   └── ...
│   │   └── ...
│   │
│   ├── HR/                                # Personnel
│   │   ├── HR.Domain/
│   │   │   ├── Entities/
│   │   │   │   ├── MilitaryPerson.cs
│   │   │   │   ├── Civilian.cs
│   │   │   │   └── Rank.cs
│   │   │   └── ...
│   │   └── ...
│   │
│   ├── Workflow/                          # Workflow Engine
│   │   ├── Workflow.Domain/
│   │   │   ├── Entities/
│   │   │   │   ├── FormType.cs
│   │   │   │   ├── FormStatus.cs
│   │   │   │   ├── FormTypeStatus.cs
│   │   │   │   └── FormTypeAction.cs
│   │   │   └── ...
│   │   └── ...
│   │
│   └── Attachments/                       # File Management
│       ├── Attachments.Domain/
│       └── ...
│
├── Gateway/                               # API Gateway
│   └── WebAPI/
│       ├── Program.cs
│       ├── appsettings.json
│       ├── Middlewares/
│       │   ├── ExceptionHandlingMiddleware.cs
│       │   └── AuditMiddleware.cs
│       └── Extensions/
│           └── ServiceCollectionExtensions.cs
│
└── Tests/
    ├── Identity.UnitTests/
    ├── Contracts.UnitTests/
    ├── Contracts.IntegrationTests/
    └── ...
```

### 2.3 SOLID Principles Applied

#### Single Responsibility

```csharp
// BEFORE: God service
public class ProcessService {
    public Task ContProcess(...) { }
    public Task InvProcess(...) { }
    public Task InvItProcess(...) { }
}

// AFTER: One handler per command
public class ProcessContractCommandHandler : IRequestHandler<ProcessContractCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ProcessContractCommand command, CancellationToken ct)
    {
        // Only contract processing logic
    }
}

public class ProcessInvoiceCommandHandler : IRequestHandler<ProcessInvoiceCommand, Result<Guid>>
{
    public async Task<Result<Guid>> Handle(ProcessInvoiceCommand command, CancellationToken ct)
    {
        // Only invoice processing logic
    }
}
```

#### Open/Closed

```csharp
// Module registration - extend without modifying
public static class IdentityModule
{
    public static IServiceCollection AddIdentityModule(this IServiceCollection services)
    {
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddMediatR(cfg => cfg.RegisterServicesFromAssembly(typeof(IdentityModule).Assembly));
        return services;
    }
}

// Program.cs - just add new modules
services.AddIdentityModule();
services.AddOrganizationModule();
services.AddContractsModule();  // New module = one line
```

#### Interface Segregation

```csharp
// BEFORE: Fat interface
public interface IBaseRepository<TKey, TEntity>
{
    Task<TEntity> GetByIdAsync(...);
    Task<IEnumerable<TEntity>> GetAllAsync(...);
    Task<IEnumerable<TEntity>> GetAllAsyncOldVersion(...);
    Task<TEntity> AddAsync(...);
    Task UpdateAsync(...);
    Task DeleteAsync(...);
    Task<IEnumerable<TEntity>> FindAsync(...);
    Task<int> CountAsync(...);
    // ... 15 more methods
}

// AFTER: Segregated interfaces
public interface IReadRepository<TEntity>
{
    Task<TEntity?> GetByIdAsync(Guid id);
    Task<IEnumerable<TEntity>> GetAllAsync();
}

public interface IWriteRepository<TEntity>
{
    Task<TEntity> AddAsync(TEntity entity);
    Task UpdateAsync(TEntity entity);
    Task DeleteAsync(Guid id);
}

public interface IQueryableRepository<TEntity>
{
    IQueryable<TEntity> AsQueryable();
}

// Compose as needed
public interface IContractRepository : 
    IReadRepository<Contract>, 
    IWriteRepository<Contract>,
    IQueryableRepository<Contract>
{
    Task<Contract?> GetByNumberAsync(string contractNumber);
}
```

#### Dependency Inversion

```csharp
// Domain layer defines interfaces
// Contracts.Domain/Interfaces/IContractRepository.cs
public interface IContractRepository
{
    Task<Contract?> GetByIdAsync(Guid id);
    Task<Contract> AddAsync(Contract contract);
}

// Infrastructure implements them
// Contracts.Infrastructure/Repositories/ContractRepository.cs
public class ContractRepository : IContractRepository
{
    private readonly ContractsDbContext _context;
    
    public async Task<Contract?> GetByIdAsync(Guid id)
        => await _context.Contracts.FindAsync(id);
}

// Application depends on abstractions
// Contracts.Application/Commands/CreateContract/CreateContractCommandHandler.cs
public class CreateContractCommandHandler
{
    private readonly IContractRepository _repository;  // Interface, not implementation
    
    public CreateContractCommandHandler(IContractRepository repository)
    {
        _repository = repository;
    }
}
```

### 2.4 CQRS Pattern with MediatR

```csharp
// Command - Write operation
public record CreateContractCommand(
    string ContractName,
    string ContractNumber,
    decimal ContractValue,
    Guid VendorId,
    Guid SiteId
) : IRequest<Result<Guid>>;

// Command Handler
public class CreateContractCommandHandler : IRequestHandler<CreateContractCommand, Result<Guid>>
{
    private readonly IContractRepository _repository;
    private readonly ICurrentUser _currentUser;
    private readonly IPermissionService _permissions;
    
    public async Task<Result<Guid>> Handle(CreateContractCommand command, CancellationToken ct)
    {
        // 1. Check permissions
        var canCreate = await _permissions.CheckAsync(_currentUser.Id, "contracts", "create", command.SiteId);
        if (!canCreate) return Result.Forbidden("No permission to create contracts for this site");
        
        // 2. Create entity
        var contract = new Contract(
            command.ContractName,
            command.ContractNumber,
            command.ContractValue,
            command.VendorId,
            command.SiteId
        );
        
        // 3. Save
        await _repository.AddAsync(contract);
        
        return Result.Success(contract.Id);
    }
}

// Query - Read operation
public record GetContractsQuery(
    int Page,
    int PageSize,
    string? Search
) : IRequest<PagedResult<ContractDto>>;

// Query Handler
public class GetContractsQueryHandler : IRequestHandler<GetContractsQuery, PagedResult<ContractDto>>
{
    private readonly IContractRepository _repository;
    private readonly ICurrentUser _currentUser;
    private readonly ISiteHierarchyService _siteHierarchy;
    private readonly IMapper _mapper;
    
    public async Task<PagedResult<ContractDto>> Handle(GetContractsQuery query, CancellationToken ct)
    {
        var accessibleSites = await _siteHierarchy.GetAccessibleSitesAsync(_currentUser.SiteId);
        
        var contracts = await _repository.AsQueryable()
            .Where(c => accessibleSites.Contains(c.SiteId))
            .Where(c => !c.IsDeleted)
            .OrderByDescending(c => c.CreatedTimestamp)
            .ToPagedResultAsync(query.Page, query.PageSize);
        
        return _mapper.Map<PagedResult<ContractDto>>(contracts);
    }
}
```

### 2.5 Module Extraction Ready

Each module is self-contained and can be extracted to its own microservice:

```yaml
# Before extraction: Single monolith
src/
├── Modules/
│   ├── Identity/
│   ├── Contracts/
│   └── Invoicing/
└── Gateway/WebAPI/

# After extraction: Independent services
identity-service/
├── src/
│   ├── Identity.Domain/
│   ├── Identity.Application/
│   ├── Identity.Infrastructure/
│   └── Identity.API/
└── Dockerfile

contracts-service/
├── src/
│   ├── Contracts.Domain/
│   ├── Contracts.Application/
│   ├── Contracts.Infrastructure/
│   └── Contracts.API/
└── Dockerfile
```

---

## Part 3: Migration Strategy

### Phase 1: Create Module Structure

1. Create `src/Core/` with shared abstractions
2. Create `src/Modules/` folder
3. Start with Identity module (highest risk if broken)

### Phase 2: Extract Entities to Modules

Move entities from flat `Domain/Entities/References/` to module-specific domains:
- [Contract.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Domain/Entities/References/Contract.cs) → `Modules/Contracts/Contracts.Domain/Entities/`
- [Invoice.cs](file:///e:/Contract-Management-System-Project/Contract-Management-System-Backend/Domain/Entities/References/Invoice.cs) → `Modules/Invoicing/Invoicing.Domain/Entities/`

### Phase 3: Convert Services to CQRS

Replace service methods with Command/Query handlers:
- `ContractService.AddContract()` → `CreateContractCommandHandler`
- `ContractService.GetAll()` → `GetContractsQueryHandler`

### Phase 4: Update Controllers

Controllers become thin, just dispatching commands/queries:
```csharp
[HttpPost]
public async Task<IActionResult> Create([FromBody] CreateContractRequest request)
{
    var command = _mapper.Map<CreateContractCommand>(request);
    var result = await _mediator.Send(command);
    return result.Match(
        success => Created($"/api/contracts/{success}", success),
        failure => Problem(failure)
    );
}
```
