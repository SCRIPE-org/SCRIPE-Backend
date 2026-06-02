# Add an API Endpoint

This tutorial shows how to add a new API endpoint following template conventions.

## Step 1: Create the Controller

`API/Controllers/InvoicesController.cs`:

```csharp
using Core.Application.Authorization;
using AstraFlow.Mediator;
using Microsoft.AspNetCore.Mvc;
using YourModule.Application.Commands.Invoice;
using YourModule.Application.Queries.Invoice;
using YourModule.Application.DTOs;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Produces("application/json")]
public class InvoicesController : ControllerBase
{
    private readonly IMediator _mediator;

    public InvoicesController(IMediator mediator)
    {
        _mediator = mediator;
    }
}
```

## Step 2: Add CRUD Endpoints

### Create

```csharp
/// <summary>
/// Create a new invoice
/// </summary>
[HttpPost]
[PermissionRequired("invoices.create")]
[ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
[ProducesResponseType(StatusCodes.Status401Unauthorized)]
public async Task<IActionResult> Create([FromBody] CreateInvoiceRequest request)
{
    var command = new CreateInvoiceCommand(
        request.InvoiceNumber,
        request.Amount,
        request.IssueDate,
        request.DueDate,
        request.Description,
        request.ContractId
    );

    var result = await _mediator.Send(command);

    if (result.IsFailure)
    {
        return result.Error.Type switch
        {
            "NotFound" => NotFound(new { error = result.Error.Description }),
            "Conflict" => Conflict(new { error = result.Error.Description }),
            "Validation" => BadRequest(new { error = result.Error.Description }),
            _ => BadRequest(new { error = result.Error.Description })
        };
    }

    return Ok(new { id = result.Value });
}
```

### Read (Single)

```csharp
/// <summary>
/// Get invoice by ID
/// </summary>
[HttpGet("{id}")]
[PermissionRequired("invoices.view")]
[ProducesResponseType(typeof(InvoiceResponse), StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
public async Task<IActionResult> GetById(string id)
{
    var result = await _mediator.Send(new GetInvoiceByIdQuery(id));

    if (result.IsFailure)
        return NotFound(new { error = result.Error.Description });

    return Ok(result.Value);
}
```

### Read (List)

```csharp
/// <summary>
/// Get all invoices with pagination
/// </summary>
[HttpGet]
[PermissionRequired("invoices.view")]
[ProducesResponseType(typeof(PagedResult<InvoiceResponse>), StatusCodes.Status200OK)]
public async Task<IActionResult> GetAll(
    [FromQuery] int page = 1,
    [FromQuery] int pageSize = 20,
    [FromQuery] string? search = null,
    [FromQuery] string? contractId = null)
{
    var result = await _mediator.Send(new GetInvoicesQuery(page, pageSize, search, contractId));

    if (result.IsFailure)
        return BadRequest(new { error = result.Error.Description });

    return Ok(result.Value);
}
```

### Update

```csharp
/// <summary>
/// Update an invoice
/// </summary>
[HttpPut("{id}")]
[PermissionRequired("invoices.update")]
[ProducesResponseType(StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
public async Task<IActionResult> Update(string id, [FromBody] UpdateInvoiceRequest request)
{
    var command = new UpdateInvoiceCommand(
        id,
        request.Amount,
        request.DueDate,
        request.Description
    );

    var result = await _mediator.Send(command);

    if (result.IsFailure)
        return NotFound(new { error = result.Error.Description });

    return Ok(new { success = true });
}
```

### Delete

```csharp
/// <summary>
/// Delete an invoice (soft delete)
/// </summary>
[HttpDelete("{id}")]
[PermissionRequired("invoices.delete")]
[ProducesResponseType(StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
public async Task<IActionResult> Delete(string id)
{
    var result = await _mediator.Send(new DeleteInvoiceCommand(id));

    if (result.IsFailure)
        return NotFound(new { error = result.Error.Description });

    return Ok(new { success = true });
}
```

## Step 3: Add Custom Actions

```csharp
/// <summary>
/// Approve an invoice
/// </summary>
[HttpPost("{id}/approve")]
[PermissionRequired("invoices.approve")]
[ProducesResponseType(StatusCodes.Status200OK)]
[ProducesResponseType(StatusCodes.Status404NotFound)]
[ProducesResponseType(StatusCodes.Status400BadRequest)]
public async Task<IActionResult> Approve(string id, [FromBody] ApproveInvoiceRequest request)
{
    var result = await _mediator.Send(new ApproveInvoiceCommand(id, request.Notes));

    if (result.IsFailure)
    {
        return result.Error.Type switch
        {
            "NotFound" => NotFound(new { error = result.Error.Description }),
            _ => BadRequest(new { error = result.Error.Description })
        };
    }

    return Ok(new { success = true });
}
```

## Response Pattern

### Success

```json
// Single item
{
  "id": "encrypted-id",
  "invoiceNumber": "INV-001",
  ...
}

// List
{
  "items": [...],
  "totalCount": 100,
  "page": 1,
  "pageSize": 20
}

// Action without return
{
  "success": true
}
```

### Error

```json
{
  "error": "Description of what went wrong"
}
```

## Helper Method (Optional)

Create a base controller:

```csharp
public abstract class ApiControllerBase : ControllerBase
{
    protected IActionResult HandleResult<T>(Result<T> result)
    {
        if (result.IsSuccess)
            return Ok(result.Value);

        return result.Error.Type switch
        {
            "NotFound" => NotFound(new { error = result.Error.Description }),
            "Conflict" => Conflict(new { error = result.Error.Description }),
            "Validation" => BadRequest(new { error = result.Error.Description }),
            "Unauthorized" => Unauthorized(new { error = result.Error.Description }),
            "Forbidden" => Forbid(),
            _ => BadRequest(new { error = result.Error.Description })
        };
    }
}
```

Usage:

```csharp
[HttpGet("{id}")]
[PermissionRequired("invoices.view")]
public async Task<IActionResult> GetById(string id)
{
    return HandleResult(await _mediator.Send(new GetInvoiceByIdQuery(id)));
}
```

## Best Practices

### ✅ Do

- Use `[ApiController]` attribute
- Document with XML comments
- Use `[ProducesResponseType]`
- Return consistent response format
- Use IDs as strings (encrypted)

### ❌ Don't

- Put business logic in controllers
- Return raw entities
- Skip authorization attributes
- Use verbs in URLs (use REST conventions)
