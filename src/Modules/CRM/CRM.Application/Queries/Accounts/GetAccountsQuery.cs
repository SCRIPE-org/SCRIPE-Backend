using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using CRM.Application.DTOs.Accounts;

namespace CRM.Application.Queries.Accounts;

/// <summary>
/// Query to retrieve a paginated, visibility-scoped list of commercial CRM Accounts.
/// </summary>
public sealed record GetAccountsQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    string? TierCode = null,
    IReadOnlyCollection<Guid>? CallerTeamIds = null,
    string? SortBy = null,
    string? SortDirection = null,
    string? Scope = null,
    string? OwnerUserId = null,
    string? OwnerTeamId = null
) : IQuery<Result<PagedResult<CrmAccountDto>>>, IRequireFeature
{
    public string RequiredFeatureName => "CRM.Enabled";
}
