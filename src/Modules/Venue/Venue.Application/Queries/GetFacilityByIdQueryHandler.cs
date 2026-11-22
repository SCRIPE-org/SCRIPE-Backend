using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Application.Mapping;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// Handler for GetFacilityByIdQuery.
/// </summary>
public sealed class GetFacilityByIdQueryHandler
    : IRequestHandler<GetFacilityByIdQuery, Result<FacilityResponse>>
{
    private readonly IFacilityRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l;
    private readonly FacilityOperationalScopeGuard _scopeGuard;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetFacilityByIdQueryHandler"/> class.
    /// </summary>
    public GetFacilityByIdQueryHandler(
        IFacilityRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper secureIds,
        ILocalizer localizer,
        FacilityOperationalScopeGuard scopeGuard
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _secureIds = secureIds;
        _l = localizer;
        _scopeGuard = scopeGuard;
    }

    /// <summary>
    /// Handles the <see cref="GetFacilityByIdQuery"/> request.
    /// </summary>
    public async Task<Result<FacilityResponse>> Handle(
        GetFacilityByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("facility") }]
            );
        }
        var id = decryptedId.Value;

        var entity = await _repository.GetByIdAsync(id, ct);
        if (entity == null || entity.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("facility"));
        }

        var scopeResult = await _scopeGuard.EnsureCanAccessAsync(entity, ct);
        if (!scopeResult.IsSuccess)
            return scopeResult.Error;

        return entity.ToResponse(_secureIds);
    }
}
