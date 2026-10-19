using Core.Application.Common;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetMergeCandidatesQuery
/// </summary>
public sealed class GetMergeCandidatesQueryHandler
    : IRequestHandler<GetMergeCandidatesQuery, Result<PagedResult<MergeCandidateListResponse>>>
{
    private readonly IMergeCandidateRepository _repository;
    private readonly IMapper _mapper;

    public GetMergeCandidatesQueryHandler(
        IMergeCandidateRepository repository,
        IMapper mapper)
    {
        _repository = repository;
        _mapper = mapper;
    }

    public async Task<Result<PagedResult<MergeCandidateListResponse>>> Handle(
        GetMergeCandidatesQuery request,
        CancellationToken ct)
    {
        var (items, totalCount) = request.PartyId.HasValue
            ? await _repository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                request.PartyId,
                ct)
            : await _repository.GetPagedAsync(
                request.Page,
                request.PageSize,
                request.Search,
                ct);

        var dtos = _mapper.Map<List<MergeCandidateListResponse>>(items);
        return new PagedResult<MergeCandidateListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize);
    }
}
