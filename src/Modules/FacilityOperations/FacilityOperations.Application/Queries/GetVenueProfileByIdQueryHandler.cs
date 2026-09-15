using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mapper;
using AstraFlow.Mediator;
using FacilityOperations.Application.DTOs;
using FacilityOperations.Application.Authorization;
using FacilityOperations.Domain.Interfaces;

namespace FacilityOperations.Application.Queries;

/// <summary>
/// Handler for GetVenueProfileByIdQuery
/// </summary>
public sealed class GetVenueProfileByIdQueryHandler
    : IRequestHandler<GetVenueProfileByIdQuery, Result<VenueProfileResponse>>
{
    private readonly IVenueProfileRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly FacilityOperationalScopeGuard _scopeGuard;

    public GetVenueProfileByIdQueryHandler(
        IVenueProfileRepository repository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        ILocalizer localizer,
        FacilityOperationalScopeGuard scopeGuard)
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _l = localizer;
        _scopeGuard = scopeGuard;
    }

    public async Task<Result<VenueProfileResponse>> Handle(
        GetVenueProfileByIdQuery request,
        CancellationToken ct)
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("venueProfile") }]);
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("venueProfile"));
        }

        var scopeResult = await _scopeGuard.EnsureCanAccessAsync(entity, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        return _mapper.Map<VenueProfileResponse>(entity);
    }
}
