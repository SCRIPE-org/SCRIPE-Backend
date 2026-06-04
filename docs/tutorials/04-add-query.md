# Add a Query (SCRIPE)

Queries are read operations that don't change state. This tutorial shows how to add a new query.

## Query Pattern

```
Query (record) → Handler (class)
```

## Step 1: Create the Query

`YourModule.Application/Queries/Invoice/GetInvoiceByIdQuery.cs`:

```csharp
using Core.Application.Messaging;
using YourModule.Application.DTOs;

namespace YourModule.Application.Queries.Invoice;

/// <summary>
/// Get invoice by ID
/// </summary>
public sealed record GetInvoiceByIdQuery(string Id) : IQuery<InvoiceResponse>;
```

## Step 2: Create the Handler

`YourModule.Application/Queries/Invoice/GetInvoiceByIdQueryHandler.cs`:

```csharp
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using YourModule.Application.DTOs;
using YourModule.Domain.Interfaces;

namespace YourModule.Application.Queries.Invoice;

public sealed class GetInvoiceByIdQueryHandler : IQueryHandler<GetInvoiceByIdQuery, InvoiceResponse>
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetInvoiceByIdQueryHandler(
        IInvoiceRepository invoiceRepository,
        IIdEncryptionService idEncryption)
    {
        _invoiceRepository = invoiceRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<InvoiceResponse>> Handle(GetInvoiceByIdQuery request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (!id.HasValue)
        {
            return Error.NotFound("Invoice not found");
        }

        var invoice = await _invoiceRepository.GetByIdAsync(id.Value, ct);
        if (invoice == null)
        {
            return Error.NotFound("Invoice not found");
        }

        return new InvoiceResponse(
            Id: _idEncryption.Encrypt(invoice.Id),
            InvoiceNumber: invoice.InvoiceNumber,
            Amount: invoice.Amount,
            IssueDate: invoice.IssueDate,
            DueDate: invoice.DueDate,
            Description: invoice.Description,
            ContractId: _idEncryption.Encrypt(invoice.ContractId),
            CreatedAt: invoice.CreatedAt
        );
    }
}
```

## Step 3: Create List Query with Pagination

`YourModule.Application/Queries/Invoice/GetInvoicesQuery.cs`:

```csharp
using Core.Application.Common;
using Core.Application.Messaging;
using YourModule.Application.DTOs;

namespace YourModule.Application.Queries.Invoice;

public sealed record GetInvoicesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? ContractId = null
) : IQuery<PagedResult<InvoiceResponse>>;
```

`YourModule.Application/Queries/Invoice/GetInvoicesQueryHandler.cs`:

```csharp
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using YourModule.Application.DTOs;
using YourModule.Domain.Interfaces;

namespace YourModule.Application.Queries.Invoice;

public sealed class GetInvoicesQueryHandler : IQueryHandler<GetInvoicesQuery, PagedResult<InvoiceResponse>>
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IIdEncryptionService _idEncryption;

    public GetInvoicesQueryHandler(
        IInvoiceRepository invoiceRepository,
        IIdEncryptionService idEncryption)
    {
        _invoiceRepository = invoiceRepository;
        _idEncryption = idEncryption;
    }

    public async Task<Result<PagedResult<InvoiceResponse>>> Handle(
        GetInvoicesQuery request,
        CancellationToken ct)
    {
        var query = _invoiceRepository.AsNoTracking();

        // Apply filters
        if (!string.IsNullOrEmpty(request.Search))
        {
            query = query.Where(i =>
                i.InvoiceNumber.Contains(request.Search) ||
                (i.Description != null && i.Description.Contains(request.Search)));
        }

        if (!string.IsNullOrEmpty(request.ContractId))
        {
            var contractId = _idEncryption.TryDecrypt(request.ContractId);
            if (contractId.HasValue)
            {
                query = query.Where(i => i.ContractId == contractId.Value);
            }
        }

        // Get total count
        var totalCount = await query.CountAsync(ct);

        // Apply pagination
        var items = await query
            .OrderByDescending(i => i.CreatedAt)
            .Skip((request.Page - 1) * request.PageSize)
            .Take(request.PageSize)
            .Select(i => new InvoiceResponse(
                _idEncryption.Encrypt(i.Id),
                i.InvoiceNumber,
                i.Amount,
                i.IssueDate,
                i.DueDate,
                i.Description,
                _idEncryption.Encrypt(i.ContractId),
                i.CreatedAt
            ))
            .ToListAsync(ct);

        return new PagedResult<InvoiceResponse>(
            Items: items,
            TotalCount: totalCount,
            Page: request.Page,
            PageSize: request.PageSize
        );
    }
}
```

## Step 4: Use in Controller

```csharp
[HttpGet("{id}")]
[PermissionRequired("invoices.view")]
public async Task<IActionResult> GetById(string id)
{
    var result = await _mediator.Send(new GetInvoiceByIdQuery(id));

    if (result.IsFailure)
        return NotFound(new { error = result.Error.Description });

    return Ok(result.Value);
}

[HttpGet]
[PermissionRequired("invoices.view")]
public async Task<IActionResult> GetAll(
    [FromQuery] int page = 1,
    [FromQuery] int pageSize = 20,
    [FromQuery] string? search = null)
{
    var result = await _mediator.Send(new GetInvoicesQuery(page, pageSize, search));

    if (result.IsFailure)
        return BadRequest(new { error = result.Error.Description });

    return Ok(result.Value);
}
```

## Using AstraFlow Mapper (Convention-Based)

Instead of manual mapping, use AstraFlow Mapper:

```csharp
public sealed class GetInvoiceByIdQueryHandler : IQueryHandler<GetInvoiceByIdQuery, InvoiceResponse>
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IMapper _mapper;

    // ... constructor

    public async Task<Result<InvoiceResponse>> Handle(GetInvoiceByIdQuery request, CancellationToken ct)
    {
        var id = _idEncryption.TryDecrypt(request.Id);
        if (!id.HasValue)
            return Error.NotFound("Invoice not found");

        var invoice = await _invoiceRepository.GetByIdAsync(id.Value, ct);
        if (invoice == null)
            return Error.NotFound("Invoice not found");

        return _mapper.Map<InvoiceResponse>(invoice);
    }
}
```

## Best Practices

### ✅ Do

- Use `AsNoTracking()` for read-only queries
- Encrypt all IDs in responses
- Support pagination for list queries
- Use projections (Select) when possible

### ❌ Don't

- Modify data in queries
- Return entities directly (use DTOs)
- Skip pagination on list endpoints
