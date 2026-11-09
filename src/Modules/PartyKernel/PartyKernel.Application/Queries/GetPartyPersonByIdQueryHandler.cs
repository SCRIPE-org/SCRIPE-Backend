using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using PartyKernel.Application.DTOs;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetPartyPersonByIdQuery
/// </summary>
public sealed class GetPartyPersonByIdQueryHandler
    : IRequestHandler<GetPartyPersonByIdQuery, Result<PartyPersonResponse>>
{
    private readonly IPartyPersonRepository _repository;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;

    public GetPartyPersonByIdQueryHandler(
        IPartyPersonRepository repository,
        IMapper mapper,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _mapper = mapper;
        _l = localizer;
    }

    public async Task<Result<PartyPersonResponse>> Handle(
        GetPartyPersonByIdQuery request,
        CancellationToken ct
    )
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("partyPerson") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("partyPerson"));
        }

        return _mapper.Map<PartyPersonResponse>(entity);
    }
}
