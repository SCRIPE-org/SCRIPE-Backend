using Core.Application.Abstractions;
using Core.Application.Common;
using Finance.Application.DTOs;

namespace Finance.Application.Queries;

/// <summary>Paginated list of expense categories scoped to a legal entity.</summary>
public sealed record GetExpenseCategoriesQuery(
    string LegalEntityId,
    int Page = 1,
    int PageSize = 50,
    string? Search = null,
    bool? IsActive = null
) : IQuery<Result<PagedResult<ExpenseCategoryResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Finance.Enabled";
}
