using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Idempotency;
using Finance.Application.DTOs;

namespace Finance.Application.Commands;

/// <summary>Creates a new balanced draft journal entry.</summary>
public sealed record CreateJournalEntryCommand(
    string LegalEntityId,
    string AccountingPeriodId,
    string EntryNumber,
    DateOnly EntryDate,
    string Description,
    string CurrencyCode,
    string? Reference,
    IReadOnlyList<JournalEntryLineRequest> Lines,
    string? SourceModule = null,
    string? SourceReference = null
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["JournalEntries:"];
}

/// <summary>Updates an existing draft journal entry.</summary>
public sealed record UpdateJournalEntryCommand(
    string Id,
    string AccountingPeriodId,
    string EntryNumber,
    DateOnly EntryDate,
    string Description,
    string CurrencyCode,
    string? Reference,
    IReadOnlyList<JournalEntryLineRequest> Lines,
    long RowVersion = 0,
    string? SourceModule = null,
    string? SourceReference = null
) : ICommand, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["JournalEntries:"];
}

/// <summary>Soft-deletes a draft journal entry.</summary>
public sealed record DeleteJournalEntryCommand(string Id, long? RowVersion = null)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["JournalEntries:"];
}

/// <summary>Approves a validated balanced draft journal entry prior to posting.</summary>
public sealed record ApproveJournalEntryCommand(string Id, long? RowVersion = null)
    : ICommand,
        IInvalidatesCache,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["JournalEntries:"];
}

/// <summary>Atomically posts a balanced journal entry into the general ledger.</summary>
public sealed record PostJournalEntryCommand(
    string Id,
    long? RowVersion = null,
    string? IdempotencyKey = null
) : ICommand, IInvalidatesCache, IRequireFeature, IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        IdempotencyContext.ResolveAmbientKey(IdempotencyKey);
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["JournalEntries:", "GeneralLedger:", "TrialBalance:"];
}

/// <summary>Atomically creates and posts an opposite reversing journal entry for a posted entry.</summary>
public sealed record ReverseJournalEntryCommand(
    string Id,
    string Reason,
    string? ReversalPeriodId = null,
    DateOnly? ReversalDate = null,
    long? RowVersion = null
) : ICommand<string>, IInvalidatesCache, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
    public string[] CachePrefixesToInvalidate => ["JournalEntries:", "GeneralLedger:", "TrialBalance:"];
}
