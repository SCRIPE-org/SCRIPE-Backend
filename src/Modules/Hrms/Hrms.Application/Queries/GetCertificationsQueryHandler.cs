using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Application.Mapping;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetCertificationsQuery
/// </summary>
public sealed class GetCertificationsQueryHandler
    : IRequestHandler<GetCertificationsQuery, Result<PagedResult<CertificationListResponse>>>
{
    private readonly ICertificationRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetCertificationsQueryHandler(ICertificationRepository repository, SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
    }

    public async Task<Result<PagedResult<CertificationListResponse>>> Handle(
        GetCertificationsQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            request.SortBy,
            request.SortDirection,
            ct
        );

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<CertificationListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
