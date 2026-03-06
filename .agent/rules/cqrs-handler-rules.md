# NEXORA Handler Rules

> **MANDATORY** for ALL command and query handlers. These rules ensure architecture compliance.

---

## The Golden Rules

```
┌─────────────────────────────────────────────────────────────────┐
│                      COMMAND HANDLERS                           │
├─────────────────────────────────────────────────────────────────┤
│  ✅ Return Result<T> - never throw exceptions                   │
│  ✅ Use IIdEncryptionService for all IDs                        │
│  ✅ Use IUnitOfWork.SaveChangesAsync() for persistence          │
│  ✅ Use IDataScopeService for tenant filtering                  │
│  ✅ Use ICurrentUser for permission ownership checks            │
│  ✅ Separate: Command (record) → Handler (class) → Validator    │
│  ❌ NO direct DbContext access - use repositories               │
│  ❌ NO throwing exceptions for expected failures                │
│  ❌ NO calling other commands - use domain events               │
└─────────────────────────────────────────────────────────────────┘

┌─────────────────────────────────────────────────────────────────┐
│                       QUERY HANDLERS                            │
├─────────────────────────────────────────────────────────────────┤
│  ✅ Return Result<T> - never throw exceptions                   │
│  ✅ Use AsNoTracking() for read-only queries                    │
│  ✅ Encrypt all IDs in responses                                │
│  ✅ Support pagination for list queries                         │
│  ✅ Use projections (Select) when possible                      │
│  ❌ NO modifying data in queries                                │
│  ❌ NO returning entities directly - use DTOs                   │
└─────────────────────────────────────────────────────────────────┘
```

---

## Handler Structure Template

### Command Handler

```csharp
public sealed class CreateSomethingCommandHandler : ICommandHandler<CreateSomethingCommand, string>
{
    // Required dependencies
    private readonly ISomethingRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IDataScopeService _dataScopeService;  // For tenant filtering
    private readonly ICurrentUser _currentUser;            // For permission checks

    public async Task<Result<string>> Handle(CreateSomethingCommand request, CancellationToken ct)
    {
        // 1. Validate business rules (uniqueness, etc.)
        // 2. Decrypt foreign key IDs
        // 3. Validate foreign entities exist
        // 4. Check data scope (tenant access)
        // 5. Create/modify entity
        // 6. Persist (UnitOfWork)
        // 7. Return result (encrypted ID or bool)
    }
}
```

### Query Handler

```csharp
public sealed class GetSomethingQueryHandler : IQueryHandler<GetSomethingQuery, SomethingResponse>
{
    private readonly ISomethingRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;  // Or manual mapping

    public async Task<Result<SomethingResponse>> Handle(GetSomethingQuery request, CancellationToken ct)
    {
        // 1. Decrypt ID
        // 2. Query with AsNoTracking()
        // 3. Apply filters
        // 4. Map to DTO (encrypt IDs in response)
        // 5. Return result
    }
}
```

---

## Error Types

| Error Type | HTTP Status | Use Case |
|------------|-------------|----------|
| `Error.NotFound()` | 404 | Entity doesn't exist |
| `Error.Validation()` | 400 | Business rule violation |
| `Error.Conflict()` | 409 | Duplicate entry |
| `Error.Unauthorized()` | 401 | Not authenticated |
| `Error.Forbidden()` | 403 | Not authorized |

---

## Security Rules

### 1. Permission Ownership Validation

```csharp
// ✅ REQUIRED: Users can only assign permissions they have
var userPermissionCodes = _currentUser.Permissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
if (!userPermissionCodes.Contains(permissionCode))
{
    return Error.Forbidden($"Cannot assign permission '{permissionCode}' that you do not have.");
}
```

### 2. Role Priority Validation

```csharp
// ✅ REQUIRED: Users cannot create roles with higher priority than their own
var admin = await _adminRepository.GetWithRolesAsync(_currentUser.Id.Value, ct);
var userMinPriority = admin.AdminRoles.Select(ar => ar.Role!.Priority).Min();

if (request.Priority < userMinPriority)
{
    return Error.Validation($"Cannot set role priority to {request.Priority}. Your minimum priority is {userMinPriority}.");
}
```

### 3. Tenant Data Scope

```csharp
// ✅ REQUIRED: Filter data by tenant access
var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync("roles.view", ct);

if (accessibleTenantIds != null && !accessibleTenantIds.Contains(role.TenantId.Value))
{
    return Error.NotFound("Role not found"); // Don't reveal existence
}
```

---

## Controller Rules

```csharp
[ApiController]
[Route("api/[controller]")]
[AdminOnly]
public class SomethingController : ControllerBase
{
    private readonly IMediator _mediator;

    // ✅ REQUIRED: Use [PermissionRequired] attribute
    [HttpGet]
    [PermissionRequired("something.view")]
    public async Task<IActionResult> GetAll([FromQuery] int page = 1)
    {
        var result = await _mediator.Send(new GetSomethingQuery(page));
        return result.IsSuccess ? Ok(result.Value) : BadRequest(new { error = result.Error.Message });
    }
}
```

---

## File Structure

```
Module.Application/
├── Commands/
│   └── Entity/
│       ├── CreateEntityCommand.cs       # record
│       ├── CreateEntityCommandHandler.cs # sealed class
│       └── CreateEntityCommandValidator.cs # FluentValidation
├── Queries/
│   └── Entity/
│       ├── GetEntityQuery.cs            # record
│       └── GetEntityQueryHandler.cs     # sealed class
├── DTOs/
│   └── Entity/
│       ├── EntityResponse.cs
│       └── CreateEntityRequest.cs
└── Mapping/
    └── EntityMappingProfile.cs
```

---

## Checklist

Before pushing any handler code:

- [ ] Uses `Result<T>` return type, not exceptions
- [ ] Decrypts incoming IDs with `IIdEncryptionService`
- [ ] Encrypts outgoing IDs in DTOs
- [ ] Uses `IUnitOfWork.SaveChangesAsync()` for writes
- [ ] Uses `IDataScopeService` for tenant filtering
- [ ] Command has matching Validator class
- [ ] Handler class is `sealed`
- [ ] Command/Query is `sealed record`
- [ ] Controller endpoint has `[PermissionRequired]` attribute
