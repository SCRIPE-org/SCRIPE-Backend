using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetQualificationsQuery
/// </summary>
public sealed class GetQualificationsQueryHandler
    : IRequestHandler<GetQualificationsQuery, Result<PagedResult<QualificationListResponse>>>
{
    private readonly IQualificationRepository _repository;
    private readonly IMapper _mapper;

    public GetQualificationsQueryHandler(IQualificationRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<QualificationListResponse>>> Handle(
        GetQualificationsQuery request,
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

        var dtos = _mapper.Map<List<QualificationListResponse>>(items);
        return new PagedResult<QualificationListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
