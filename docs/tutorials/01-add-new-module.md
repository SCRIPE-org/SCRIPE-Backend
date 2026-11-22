# Add a New Module

This tutorial shows how to add a complete new module (e.g., `Contracts`, `Products`, `Orders`) to the template.

## Prerequisites

- Understanding of the [architecture](../architecture.md)
- The template running locally

## Step 1: Create the Project Structure

Create 3 new class library projects in `src/Modules/YourModule/`:

```bash
# From solution root
dotnet new classlib -n YourModule.Domain -o src/Modules/YourModule/YourModule.Domain
dotnet new classlib -n YourModule.Application -o src/Modules/YourModule/YourModule.Application
dotnet new classlib -n YourModule.Infrastructure -o src/Modules/YourModule/YourModule.Infrastructure

# Add to solution
dotnet sln add src/Modules/YourModule/YourModule.Domain
dotnet sln add src/Modules/YourModule/YourModule.Application
dotnet sln add src/Modules/YourModule/YourModule.Infrastructure
```

## Step 2: Add Project References

### YourModule.Domain.csproj

```xml
<ItemGroup>
  <ProjectReference Include="..\..\..\Core\Core.Domain\Core.Domain.csproj" />
</ItemGroup>
```

### YourModule.Application.csproj

```xml
<ItemGroup>
  <ProjectReference Include="..\YourModule.Domain\YourModule.Domain.csproj" />
  <ProjectReference Include="..\..\..\Core\Core.Application\Core.Application.csproj" />
</ItemGroup>
<ItemGroup>
  <PackageReference Include="AstraFlow.Mediator" />
  <PackageReference Include="AstraFlow.Mapper" />
  <PackageReference Include="AstraFlow.Generators" OutputItemType="Analyzer" ReferenceOutputAssembly="false" PrivateAssets="all" />
</ItemGroup>
```

Package versions are centrally managed in `Directory.Packages.props`. Keep generator references private and scoped to application projects; do not add package versions to project references.

### YourModule.Infrastructure.csproj

```xml
<ItemGroup>
  <ProjectReference Include="..\YourModule.Application\YourModule.Application.csproj" />
  <ProjectReference Include="..\..\..\Core\Core.Infrastructure\Core.Infrastructure.csproj" />
</ItemGroup>
```

## Step 3: Create Domain Layer

### Create an Entity

`YourModule.Domain/Entities/Contract.cs`:

```csharp
using Core.Domain.Primitives;

namespace YourModule.Domain.Entities;

public class Contract : AuditableEntity<Guid>
{
    public string Title { get; set; } = string.Empty;
    public string ContractNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public Guid ClientId { get; set; }
}
```

### Create Repository Interface

`YourModule.Domain/Interfaces/IContractRepository.cs`:

```csharp
using Core.Domain.Abstractions;
using YourModule.Domain.Entities;

namespace YourModule.Domain.Interfaces;

public interface IContractRepository : IRepository<Contract, Guid>
{
    Task<Contract?> GetByContractNumberAsync(string number, CancellationToken ct = default);
    Task<bool> ContractNumberExistsAsync(string number, Guid? excludeId = null, CancellationToken ct = default);
}
```

## Step 4: Create Application Layer

### Create DTOs

`YourModule.Application/DTOs/ContractDtos.cs`:

```csharp
namespace YourModule.Application.DTOs;

public record CreateContractRequest(
    string Title,
    string ContractNumber,
    decimal Amount,
    DateTime StartDate,
    DateTime? EndDate,
    string ClientId  // Encrypted
);

public record ContractResponse(
    string Id,
    string Title,
    string ContractNumber,
    decimal Amount,
    DateTime StartDate,
    DateTime? EndDate,
    DateTime CreatedAt
);
```

### Create Command

`YourModule.Application/Commands/CreateContractCommand.cs`:

```csharp
using Core.Application.Messaging;

namespace YourModule.Application.Commands;

public sealed record CreateContractCommand(
    string Title,
    string ContractNumber,
    decimal Amount,
    DateTime StartDate,
    DateTime? EndDate,
    string ClientId
) : ICommand<string>;
```

### Create Command Handler

`YourModule.Application/Commands/CreateContractCommandHandler.cs`:

```csharp
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using YourModule.Domain.Entities;
using YourModule.Domain.Interfaces;

namespace YourModule.Application.Commands;

public sealed class CreateContractCommandHandler : ICommandHandler<CreateContractCommand, string>
{
    private readonly IContractRepository _contractRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public CreateContractCommandHandler(
        IContractRepository contractRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork)
    {
        _contractRepository = contractRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<string>> Handle(CreateContractCommand request, CancellationToken ct)
    {
        // Validate uniqueness
        if (await _contractRepository.ContractNumberExistsAsync(request.ContractNumber, null, ct))
        {
            return Error.Conflict($"Contract number '{request.ContractNumber}' already exists");
        }

        // Decrypt client ID
        var clientId = _idEncryption.TryDecrypt(request.ClientId);
        if (!clientId.HasValue)
            return Error.Validation("Invalid client ID");

        // Create entity
        var contract = new Contract
        {
            Id = Guid.NewGuid(),
            Title = request.Title,
            ContractNumber = request.ContractNumber,
            Amount = request.Amount,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            ClientId = clientId.Value,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        await _contractRepository.AddAsync(contract, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return _idEncryption.Encrypt(contract.Id);
    }
}
```

### Create Dependency Injection

`YourModule.Application/DependencyInjection.cs`:

```csharp
using Microsoft.Extensions.DependencyInjection;
using System.Reflection;

namespace YourModule.Application;

public static class DependencyInjection
{
    public static Type GetAssembly() => typeof(DependencyInjection);
}
```

## Step 5: Create Infrastructure Layer

### Create DbContext

`YourModule.Infrastructure/Persistence/YourModuleDbContext.cs`:

```csharp
using Core.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using YourModule.Domain.Entities;

namespace YourModule.Infrastructure.Persistence;

public class YourModuleDbContext : BaseDbContext
{
    public YourModuleDbContext(DbContextOptions<YourModuleDbContext> options, DatabaseOptions databaseOptions)
        : base(options, databaseOptions)
    {
    }

    public DbSet<Contract> Contracts => Set<Contract>();
}
```

### Create Repository

`YourModule.Infrastructure/Persistence/ContractRepository.cs`:

```csharp
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using YourModule.Domain.Entities;
using YourModule.Domain.Interfaces;

namespace YourModule.Infrastructure.Persistence;

public class ContractRepository : Repository<Contract, Guid>, IContractRepository
{
    public ContractRepository(YourModuleDbContext context) : base(context)
    {
    }

    public async Task<Contract?> GetByContractNumberAsync(string number, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(c => c.ContractNumber == number, ct);
    }

    public async Task<bool> ContractNumberExistsAsync(string number, Guid? excludeId = null, CancellationToken ct = default)
    {
        return await ExistsAsync(c =>
            c.ContractNumber == number &&
            (excludeId == null || c.Id != excludeId.Value), ct);
    }
}
```

### Create DI Registration

`YourModule.Infrastructure/DependencyInjection.cs`:

```csharp
using Core.Infrastructure.Database;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using YourModule.Domain.Interfaces;
using YourModule.Infrastructure.Persistence;

namespace YourModule.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddYourModule(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Register DbContext
        services.AddDatabase<YourModuleDbContext>(configuration);

        // Register repositories
        services.AddScoped<IContractRepository, ContractRepository>();

        return services;
    }
}
```

## Step 6: Register in API

### Update Program.cs

```csharp
// Add after Identity module registration
builder.Services.AddYourModule(builder.Configuration);
```

### Update Core Application

```csharp
// In AddCoreApplication call, add your module's assembly
builder.Services.AddCoreApplication(
    Identity.Application.DependencyInjection.GetAssembly(),
    YourModule.Application.DependencyInjection.GetAssembly()  // Add this
);
```

## Step 7: Create Controller

`API/Controllers/ContractsController.cs`:

```csharp
using Core.Application.Authorization;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Mvc;
using YourModule.Application.Commands;
using YourModule.Application.DTOs;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ContractsController : ControllerBase
{
    private readonly IMediator _mediator;

    public ContractsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost]
    [PermissionRequired("contracts.create")]
    public async Task<IActionResult> Create([FromBody] CreateContractRequest request)
    {
        var command = new CreateContractCommand(
            request.Title,
            request.ContractNumber,
            request.Amount,
            request.StartDate,
            request.EndDate,
            request.ClientId
        );

        var result = await _mediator.Send(command);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error.Description });

        return Ok(new { id = result.Value });
    }
}
```

## Step 8: Create Permission

Add to database seeder or create via API:

- `contracts.view`
- `contracts.create`
- `contracts.update`
- `contracts.delete`

## Summary

You've created a complete module with:

- ✅ Domain layer (Entity, Repository Interface)
- ✅ Application layer (Command, Handler, DTOs)
- ✅ Infrastructure layer (DbContext, Repository, DI)
- ✅ API layer (Controller)
- ✅ Permission-based authorization

The module follows:

- SOLID principles (one class per file)
- SCRIPE pattern (commands return `Result<T>`)
- Clean Architecture (dependencies flow inward)
