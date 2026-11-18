using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using OrganizationCore.Application.DTOs;
using OrganizationCore.Application.Mapping;
using OrganizationCore.Domain.Interfaces;

namespace OrganizationCore.Application.Queries;

/// <summary>
/// Handler for GetBranchesQuery
/// </summary>
public sealed class GetBranchesQueryHandler
    : IRequestHandler<GetBranchesQuery, Result<PagedResult<BranchListResponse>>>
{
    private readonly IBranchRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetBranchesQueryHandler(IBranchRepository repository, SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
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

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<BranchListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
