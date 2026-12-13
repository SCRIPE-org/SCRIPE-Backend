using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Application.DTOs;

namespace Finance.Application.Queries;

/// <summary>Queries general ledger movements and running balances derived from posted journal entries.</summary>
public sealed record GetGeneralLedgerQuery(
    string LegalEntityId,
    string AccountingAccountId,
    string? AccountingPeriodId = null,
    DateOnly? FromDate = null,
    DateOnly? ToDate = null,
    string? BranchId = null,
    string? DepartmentId = null,
    string? Search = null,
    int Page = 1,
    int PageSize = 50
) : IQuery<Result<GeneralLedgerResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>Queries a single posted or reversed journal entry for general ledger drill-down.</summary>
public sealed record GetGeneralLedgerEntryDetailQuery(string LegalEntityId, string JournalEntryId)
    : IQuery<Result<JournalEntryResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}
