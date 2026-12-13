using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Application.DTOs;

namespace Finance.Application.Queries;

/// <summary>Gets paginated journal entries scoped to a legal entity.</summary>
public sealed record GetJournalEntriesQuery(
    string LegalEntityId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? AccountingPeriodId = null,
    int? Status = null
) : IQuery<Result<PagedResult<JournalEntryListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>Gets a single journal entry with ordered lines by encrypted ID.</summary>
public sealed record GetJournalEntryByIdQuery(string Id)
    : IQuery<Result<JournalEntryResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}
