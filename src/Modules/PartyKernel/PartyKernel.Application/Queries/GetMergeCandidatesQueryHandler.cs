using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Mapping;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetMergeCandidatesQuery
/// </summary>
public sealed class GetMergeCandidatesQueryHandler
    : IRequestHandler<GetMergeCandidatesQuery, Result<PagedResult<MergeCandidateListResponse>>>
{
    private readonly IMergeCandidateRepository _repository;
    private readonly SecureIdMapper _ids;

    public GetMergeCandidatesQueryHandler(IMergeCandidateRepository repository, SecureIdMapper ids)
    {
        _repository = repository;
        _ids = ids;
    }

    public async Task<Result<PagedResult<MergeCandidateListResponse>>> Handle(
        GetMergeCandidatesQuery request,
        CancellationToken ct
    )
    {
        var (items, totalCount) = request.PartyId.HasValue
            ? await _repository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                request.PartyId,
                ct
            )
            : await _repository.GetPagedAsync(request.Page, request.PageSize, request.Search, ct);

        var dtos = items.Select(item => item.ToListResponse(_ids)).ToList();
        return new PagedResult<MergeCandidateListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
