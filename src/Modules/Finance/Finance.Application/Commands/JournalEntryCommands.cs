using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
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
    IReadOnlyList<JournalEntryLineRequest> Lines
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
    long RowVersion = 0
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
