using Core.Application.Common;
using Core.Application.Abstractions;
using Core.Application.Caching;
using AstraFlow.Mediator;
using Finance.Application.DTOs;

namespace Finance.Application.Queries;

/// <summary>
/// Get accountingAccounts with pagination
/// </summary>
public sealed record GetAccountingAccountsQuery(
string LegalEntityId,
int Page = 1,
int PageSize = 20,
string? Search = null,
int? AccountType = null,
bool? IsActive = null,
bool? IsPostable = null,
string? ParentAccountId = null,
bool RootsOnly = false
) : IQuery<Result<PagedResult<AccountingAccountListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}

/// <summary>
/// Get accountingAccount by ID — cached for 10 minutes
/// </summary>
public sealed record GetAccountingAccountByIdQuery(string Id) : IQuery<Result<AccountingAccountResponse>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}
