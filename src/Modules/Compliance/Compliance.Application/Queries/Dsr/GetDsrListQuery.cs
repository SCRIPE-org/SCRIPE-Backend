using Compliance.Application.DTOs;
using Compliance.Domain.Enums;
using AstraFlow.Mediator;
using Core.Application.Common;

namespace Compliance.Application.Queries.Dsr;

/// <summary>
/// Query to fetch get dsr list information.
/// </summary>
public sealed record GetDsrListQuery(
    Guid? TenantId,
    DsrStatus? Status,
    DsrRequestType? RequestType,
    int Page,
    int PageSize,
    string? Search
) : IQuery<Result<PagedResult<DsrListResponse>>>;
