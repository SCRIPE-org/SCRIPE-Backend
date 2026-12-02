using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using PartyKernel.Application.DTOs;
using PartyKernel.Application.Mapping;
using PartyKernel.Domain.Interfaces;

namespace PartyKernel.Application.Queries;

/// <summary>
/// Handler for GetPartyRoleByIdQuery
/// </summary>
public sealed class GetPartyRoleByIdQueryHandler
    : IRequestHandler<GetPartyRoleByIdQuery, Result<PartyRoleResponse>>
{
    private readonly IPartyRoleRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;

    public GetPartyRoleByIdQueryHandler(
        IPartyRoleRepository repository,
        SecureIdMapper ids,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _ids = ids;
        _l = localizer;
    }

    public async Task<Result<PartyRoleResponse>> Handle(
        GetPartyRoleByIdQuery request,
        CancellationToken ct
    )
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("partyRole") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("partyRole"));
        }

        return entity.ToResponse(_ids);
    }
}
