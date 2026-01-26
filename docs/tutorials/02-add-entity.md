# Add an Entity

This tutorial shows how to add a new entity to an existing module.

## Step 1: Create the Entity

Create a new file in `YourModule.Domain/Entities/`:

```csharp
using Core.Domain.Primitives;

namespace YourModule.Domain.Entities;

/// <summary>
/// Your entity description
/// </summary>
public class Invoice : AuditableEntity<Guid>
{
    // Required fields
    public string InvoiceNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime IssueDate { get; set; }
    public DateTime DueDate { get; set; }

    // Optional fields
    public string? Description { get; set; }

    // Foreign keys
    public Guid ContractId { get; set; }

    // Navigation properties
    public Contract? Contract { get; set; }
}
```

## Step 2: Choose Base Class

| Base Class              | Use When                                       |
| ----------------------- | ---------------------------------------------- |
| `Entity<Guid>`          | Basic entity with soft delete                  |
| `AuditableEntity<Guid>` | Entity with CreatedAt, ModifiedAt tracking     |
| `AggregateRoot<Guid>`   | Root of an aggregate that raises domain events |

## Step 3: Create Repository Interface

`YourModule.Domain/Interfaces/IInvoiceRepository.cs`:

```csharp
using Core.Domain.Abstractions;
using YourModule.Domain.Entities;

namespace YourModule.Domain.Interfaces;

public interface IInvoiceRepository : IRepository<Invoice, Guid>
{
    Task<Invoice?> GetByInvoiceNumberAsync(string number, CancellationToken ct = default);
    Task<IReadOnlyList<Invoice>> GetByContractIdAsync(Guid contractId, CancellationToken ct = default);
    Task<bool> InvoiceNumberExistsAsync(string number, Guid? excludeId = null, CancellationToken ct = default);
}
```

## Step 4: Register in DbContext

Add to your module's DbContext:

```csharp
public DbSet<Invoice> Invoices => Set<Invoice>();
```

## Step 5: Create Entity Configuration (Optional)

`YourModule.Infrastructure/Persistence/Configurations/InvoiceConfiguration.cs`:

```csharp
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using YourModule.Domain.Entities;

namespace YourModule.Infrastructure.Persistence.Configurations;

public class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.HasKey(i => i.Id);

        builder.Property(i => i.InvoiceNumber)
            .IsRequired()
            .HasMaxLength(50);

        builder.HasIndex(i => i.InvoiceNumber)
            .IsUnique();

        builder.HasOne(i => i.Contract)
            .WithMany()
            .HasForeignKey(i => i.ContractId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
```

## Step 6: Create Repository Implementation

`YourModule.Infrastructure/Persistence/Repositories/InvoiceRepository.cs`:

```csharp
using Core.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using YourModule.Domain.Entities;
using YourModule.Domain.Interfaces;

namespace YourModule.Infrastructure.Persistence.Repositories;

public class InvoiceRepository : Repository<Invoice, Guid>, IInvoiceRepository
{
    public InvoiceRepository(YourModuleDbContext context) : base(context)
    {
    }

    public async Task<Invoice?> GetByInvoiceNumberAsync(string number, CancellationToken ct = default)
    {
        return await AsNoTracking()
            .FirstOrDefaultAsync(i => i.InvoiceNumber == number, ct);
    }

    public async Task<IReadOnlyList<Invoice>> GetByContractIdAsync(Guid contractId, CancellationToken ct = default)
    {
        return await FindAsync(i => i.ContractId == contractId, ct);
    }

    public async Task<bool> InvoiceNumberExistsAsync(string number, Guid? excludeId = null, CancellationToken ct = default)
    {
        return await ExistsAsync(i =>
            i.InvoiceNumber == number &&
            (excludeId == null || i.Id != excludeId.Value), ct);
    }
}
```

## Step 7: Register Repository

In your module's DI:

```csharp
services.AddScoped<IInvoiceRepository, InvoiceRepository>();
```

## Step 8: Add Migration

```bash
dotnet ef migrations add AddInvoice -p src/Modules/YourModule/YourModule.Infrastructure -s src/Host/API
```

## Entity Best Practices

### ✅ Do

- Use value objects for complex types
- Add XML documentation
- Use `string.Empty` for required strings
- Make navigation properties nullable

### ❌ Don't

- Add behavior methods to entities (use handlers instead)
- Use `DateTime.Now` (use `DateTime.UtcNow`)
- Skip validation in entities
