using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Finance.Application.DTOs;
using Finance.Domain.Expenses;

namespace Finance.Application.Commands;

/// <summary>Creates a draft operating expense with auto-generated number and allocation lines.</summary>
public sealed record CreateExpenseCommand(
    string LegalEntityId,
    DateOnly ExpenseDate,
    string Description,
    string CategoryId,
    string? PayeeName,
    string? ReferenceNumber,
    string CurrencyCode,
    decimal TaxAmount,
    ExpensePaymentMode PaymentMode,
    string? SettlementAccountId,
    string? TaxAccountId,
    string? BranchId,
    string? DepartmentId,
    IReadOnlyList<ExpenseLineRequest> Lines,
    string? IdempotencyKey = null
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["Expenses:"];
}

/// <summary>Updates an existing draft operating expense.</summary>
public sealed record UpdateExpenseCommand(
    string Id,
    DateOnly ExpenseDate,
    string Description,
    string CategoryId,
    string? PayeeName,
    string? ReferenceNumber,
    string CurrencyCode,
    decimal TaxAmount,
    ExpensePaymentMode PaymentMode,
    string? SettlementAccountId,
    string? TaxAccountId,
    string? BranchId,
    string? DepartmentId,
    IReadOnlyList<ExpenseLineRequest> Lines,
    long RowVersion = 0
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["Expenses:"];
}

/// <summary>Submits a draft operating expense for approval.</summary>
public sealed record SubmitExpenseCommand(
    string Id,
    string? Notes = null,
    long? RowVersion = null,
    string? IdempotencyKey = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["Expenses:"];
}

/// <summary>Approves a submitted operating expense.</summary>
public sealed record ApproveExpenseCommand(
    string Id,
    string? Notes = null,
    long? RowVersion = null,
    string? IdempotencyKey = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["Expenses:"];
}

/// <summary>Rejects a submitted operating expense with a mandatory reason.</summary>
public sealed record RejectExpenseCommand(
    string Id,
    string Reason,
    long? RowVersion = null,
    string? IdempotencyKey = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["Expenses:"];
}

/// <summary>Atomically posts an approved operating expense into the double-entry General Ledger.</summary>
public sealed record PostExpenseCommand(
    string Id,
    string? AccountingPeriodId = null,
    string? SettlementAccountId = null,
    long? RowVersion = null,
    string? IdempotencyKey = null
) : ICommand<string>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate =>
        ["Expenses:", "JournalEntries:", "GeneralLedger:", "TrialBalance:"];
}

/// <summary>Cancels an unposted expense or atomically reverses a posted expense's accounting journal.</summary>
public sealed record CancelExpenseCommand(
    string Id,
    string Reason,
    string? ReversalPeriodId = null,
    DateOnly? ReversalDate = null,
    long? RowVersion = null,
    string? IdempotencyKey = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate =>
        ["Expenses:", "JournalEntries:", "GeneralLedger:", "TrialBalance:"];
}

/// <summary>Uploads and attaches a receipt or supporting document to an expense.</summary>
public sealed record UploadExpenseAttachmentCommand(
    string ExpenseId,
    Stream FileStream,
    string FileName,
    long FileSize,
    string? ContentType = null,
    string? Title = null,
    string? Notes = null
) : ICommand<ExpenseAttachmentResponse>, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } = IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["Expenses:"];
}

/// <summary>Removes an attachment from a draft expense.</summary>
public sealed record DeleteExpenseAttachmentCommand(
    string ExpenseId,
    string AttachmentId
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["Expenses:"];
}
