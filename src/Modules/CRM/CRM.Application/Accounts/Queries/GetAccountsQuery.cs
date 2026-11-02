using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.Accounts.DTOs;

namespace CRM.Application.Accounts.Queries;

public sealed record GetAccountsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? TierCode = null,
    IReadOnlyCollection<Guid>? CallerTeamIds = null
) : IRequest<Result<PagedResult<CrmAccountDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
