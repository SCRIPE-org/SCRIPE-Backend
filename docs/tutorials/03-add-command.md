# Add a Command (NEXORA)

Commands are write operations that change state. This tutorial shows how to add a new command.

## Command Pattern

```
Command (record) → Handler (class) → Validator (class)
```

Each in its own file following SOLID.

## Step 1: Create the Command

`YourModule.Application/Commands/Invoice/CreateInvoiceCommand.cs`:

```csharp
using Core.Application.Messaging;

namespace YourModule.Application.Commands.Invoice;

/// <summary>
/// Create a new invoice
/// </summary>
public sealed record CreateInvoiceCommand(
    string InvoiceNumber,
    decimal Amount,
    DateTime IssueDate,
    DateTime DueDate,
    string? Description,
    string ContractId  // Encrypted
) : ICommand<string>;  // Returns encrypted ID
```

## Step 2: Create the Handler

`YourModule.Application/Commands/Invoice/CreateInvoiceCommandHandler.cs`:

```csharp
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Application.Abstractions;
using Core.Domain.Abstractions;
using YourModule.Domain.Entities;
using YourModule.Domain.Interfaces;

namespace YourModule.Application.Commands.Invoice;

public sealed class CreateInvoiceCommandHandler : ICommandHandler<CreateInvoiceCommand, string>
{
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IContractRepository _contractRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IUnitOfWork _unitOfWork;

    public CreateInvoiceCommandHandler(
        IInvoiceRepository invoiceRepository,
        IContractRepository contractRepository,
        IIdEncryptionService idEncryption,
        IUnitOfWork unitOfWork)
    {
        _invoiceRepository = invoiceRepository;
        _contractRepository = contractRepository;
        _idEncryption = idEncryption;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<string>> Handle(CreateInvoiceCommand request, CancellationToken ct)
    {
        // 1. Validate business rules
        if (await _invoiceRepository.InvoiceNumberExistsAsync(request.InvoiceNumber, null, ct))
        {
            return Error.Conflict($"Invoice number '{request.InvoiceNumber}' already exists");
        }

        // 2. Decrypt foreign keys
        var contractId = _idEncryption.TryDecrypt(request.ContractId);
        if (!contractId.HasValue)
        {
            return Error.Validation("Invalid contract ID");
        }

        // 3. Validate foreign entity exists
        var contract = await _contractRepository.GetByIdAsync(contractId.Value, ct);
        if (contract == null)
        {
            return Error.NotFound("Contract not found");
        }

        // 4. Create entity
        var invoice = new Invoice
        {
            Id = Guid.NewGuid(),
            InvoiceNumber = request.InvoiceNumber,
            Amount = request.Amount,
            IssueDate = request.IssueDate,
            DueDate = request.DueDate,
            Description = request.Description,
            ContractId = contractId.Value,
            IsActive = true,
            CreatedAt = DateTime.UtcNow
        };

        // 5. Persist
        await _invoiceRepository.AddAsync(invoice, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // 6. Return encrypted ID
        return _idEncryption.Encrypt(invoice.Id);
    }
}
```

## Step 3: Create the Validator

`YourModule.Application/Commands/Invoice/CreateInvoiceCommandValidator.cs`:

```csharp
using FluentValidation;

namespace YourModule.Application.Commands.Invoice;

public sealed class CreateInvoiceCommandValidator : AbstractValidator<CreateInvoiceCommand>
{
    public CreateInvoiceCommandValidator()
    {
        RuleFor(x => x.InvoiceNumber)
            .NotEmpty().WithMessage("Invoice number is required")
            .MaximumLength(50)
            .Matches("^[A-Z0-9-]+$").WithMessage("Invalid invoice number format");

        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("Amount must be positive");

        RuleFor(x => x.IssueDate)
            .NotEmpty().WithMessage("Issue date is required");

        RuleFor(x => x.DueDate)
            .GreaterThan(x => x.IssueDate)
            .WithMessage("Due date must be after issue date");

        RuleFor(x => x.ContractId)
            .NotEmpty().WithMessage("Contract is required");
    }
}
```

## Step 4: Use in Controller

```csharp
[HttpPost]
[PermissionRequired("invoices.create")]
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
        return BadRequest(new { error = result.Error.Description });

    return Ok(new { id = result.Value });
}
```

## Error Types

```csharp
Error.NotFound("message")      // 404
Error.Validation("message")    // 400
Error.Conflict("message")      // 409
Error.Unauthorized("message")  // 401
Error.Forbidden("message")     // 403
```

## Handler Structure Template

```csharp
public async Task<Result<TResponse>> Handle(TCommand request, CancellationToken ct)
{
    // 1. Validate business rules (uniqueness, etc.)
    // 2. Decrypt IDs
    // 3. Validate foreign entities exist
    // 4. Create/modify entity
    // 5. Persist (UnitOfWork)
    // 6. Return result (encrypted ID or bool)
}
```

## Best Practices

### ✅ Do

- One command per operation
- Validate in both Validator (format) and Handler (business rules)
- Use `sealed record` for commands
- Use `sealed class` for handlers
- Return `Result<T>` always

### ❌ Don't

- Throw exceptions for expected failures
- Include complex logic in validators
- Call other commands from a handler (use domain events)
