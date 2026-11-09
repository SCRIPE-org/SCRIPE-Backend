using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetBranchesQuery
/// </summary>
public sealed class GetBranchesQueryHandler
    : IRequestHandler<GetBranchesQuery, Result<PagedResult<BranchListResponse>>>
{
    private readonly IBranchRepository _repository;
    private readonly IMapper _mapper;

    public GetBranchesQueryHandler(IBranchRepository repository, IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<BranchListResponse>>> Handle(
        GetBranchesQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = await _repository.GetPagedAsync(
            request.Page,
            request.PageSize,
            request.Search,
            ct
        );

        var dtos = _mapper.Map<List<BranchListResponse>>(items);
        return new PagedResult<BranchListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
