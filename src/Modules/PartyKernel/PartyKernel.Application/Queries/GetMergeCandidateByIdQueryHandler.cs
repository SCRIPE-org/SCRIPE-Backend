using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetMergeCandidateByIdQuery
/// </summary>
public sealed class GetMergeCandidateByIdQueryHandler
    : IRequestHandler<GetMergeCandidateByIdQuery, Result<MergeCandidateResponse>>
{
    private readonly IMergeCandidateRepository _repository;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetMergeCandidateByIdQueryHandler(
        IMergeCandidateRepository repository,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _mapper = mapper;
        _l = localizer;
    }

    public async Task<Result<MergeCandidateResponse>> Handle(
        GetMergeCandidateByIdQuery request,
        CancellationToken ct
    )
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("mergeCandidate") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("mergeCandidate"));
        }

        return _mapper.Map<MergeCandidateResponse>(entity);
    }
}
