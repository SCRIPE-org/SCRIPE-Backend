using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Caching;
using Core.Application.Common;
using Hrms.Application.DTOs;

namespace Hrms.Application.Queries;

public sealed record GetShiftTemplatesQuery(
    int Page = 1,
    int PageSize = 20,
    string? Search = null,
    bool? IsActive = null,
    string? SortBy = null,
    string? SortDirection = null
) : IQuery<Result<PagedResult<ShiftTemplateListResponse>>>, IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
}

public sealed record GetShiftTemplateByIdQuery(string Id)
    : IQuery<Result<ShiftTemplateResponse>>,
        ICacheable,
        IRequireFeature
{
    public string RequiredFeatureName => "Hrms.Enabled";
    public string CacheKey => $"ShiftTemplates:{Id}";
    public TimeSpan? Expiration => TimeSpan.FromMinutes(10);
}
