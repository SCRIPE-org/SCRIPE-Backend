using AstraFlow.Mediator;
using Compliance.Application.DTOs;
using Compliance.Domain.Enums;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dsr;

/// <summary>
/// Query criteria record used to fetch records for get dsr list query.
/// Contains fields such as TenantId, Page, PageSize, Search.
/// </summary>
public sealed record GetDsrListQuery(
    Guid? TenantId,
    DsrStatus? Status,
    DsrRequestType? RequestType,
    int Page,
    int PageSize,
    string? Search
) : IQuery<Result<PagedResult<DsrListResponse>>>, IRequireFeature
{
    /// <inheritdoc />
    public string RequiredFeatureName => "Compliance.Enabled";
}
