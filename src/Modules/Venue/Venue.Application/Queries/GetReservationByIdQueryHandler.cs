using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>Handler for GetReservationByIdQuery.</summary>
/// <summary>
/// Represents the GetReservationByIdQueryHandler type.
/// </summary>
public sealed class GetReservationByIdQueryHandler
    : IRequestHandler<GetReservationByIdQuery, Result<ReservationResponse>>
{
    private readonly IReservationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly ISchedulableResourceRepository _resources;
    private readonly VenueOperationalScopeGuard _scope;

    public GetReservationByIdQueryHandler(
        IReservationRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer,
        ISchedulableResourceRepository resources,
        VenueOperationalScopeGuard scope
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _resources = resources;
        _scope = scope;
    }

    public async Task<Result<ReservationResponse>> Handle(
        GetReservationByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("reservation") }]
            );
        }
        var id = decryptedId.Value;

        // Same-module lookup — the tenant global query filter already scopes this to the caller's
        // tenant, so a foreign-tenant reservation id returns the identical NotFound as a missing one.
        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        }

        var resource = await _resources.GetByIdAsync(entity.ResourceId, ct);
        if (resource is null || resource.IsDeleted)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));
        var scopeResult = await _scope.EnsureCanAccessAsync(resource, ct);
        if (!scopeResult.IsSuccess)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("reservation"));

        return _mapper.Map<ReservationResponse>(entity);
    }
}
