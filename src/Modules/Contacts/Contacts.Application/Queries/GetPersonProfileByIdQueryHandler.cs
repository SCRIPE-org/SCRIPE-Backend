using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Contacts.Application.DTOs;
using Contacts.Application.Mapping;
using Contacts.Domain.Interfaces;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;

namespace Contacts.Application.Queries;

/// <summary>
/// Handler for GetPersonProfileByIdQuery
/// </summary>
public sealed class GetPersonProfileByIdQueryHandler
    : IRequestHandler<GetPersonProfileByIdQuery, Result<PersonProfileResponse>>
{
    private readonly IPersonProfileRepository _repository;
    private readonly SecureIdMapper _ids;
    private readonly ILocalizer _l;

    public GetPersonProfileByIdQueryHandler(
        IPersonProfileRepository repository,
        SecureIdMapper ids,
        ILocalizer localizer
    )
    {
        _repository = repository;
        _ids = ids;
        _l = localizer;
    }

    public async Task<Result<PersonProfileResponse>> Handle(
        GetPersonProfileByIdQuery request,
        CancellationToken ct
    )
    {
        if (request.Id == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("personProfile") }]
            );
        }
        var id = request.Id;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("personProfile"));
        }

        return entity.ToResponse(_ids);
    }
}
