using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Hrms.Application.DTOs;
using Hrms.Domain.Interfaces;

namespace Hrms.Application.Queries;

/// <summary>
/// Handler for GetEmploymentRecordsQuery
/// </summary>
public sealed class GetEmploymentRecordsQueryHandler
    : IRequestHandler<GetEmploymentRecordsQuery, Result<PagedResult<EmploymentRecordListResponse>>>
{
    private readonly IEmploymentRecordRepository _repository;
    private readonly IMapper _mapper;

    public GetEmploymentRecordsQueryHandler(IEmploymentRecordRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<EmploymentRecordListResponse>>> Handle(
        GetEmploymentRecordsQuery request,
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

        var dtos = _mapper.Map<List<EmploymentRecordListResponse>>(items);
        return new PagedResult<EmploymentRecordListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
