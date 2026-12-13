using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Application.DTOs;

namespace Finance.Application.Queries;

/// <summary>Gets paginated accounting periods scoped to a legal entity.</summary>
public sealed record GetAccountingPeriodsQuery(
    string LegalEntityId,
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    int? FiscalYear = null,
    int? Status = null
) : IQuery<Result<PagedResult<AccountingPeriodListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>Gets a single accounting period by encrypted ID.</summary>
public sealed record GetAccountingPeriodByIdQuery(string Id)
    : IQuery<Result<AccountingPeriodResponse>>,
        IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}
