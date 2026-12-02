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
/// Handler for GetVenueProfileByIdQuery.
/// </summary>
public sealed class GetVenueProfileByIdQueryHandler
    : IRequestHandler<GetVenueProfileByIdQuery, Result<VenueProfileResponse>>
{
    private readonly IVenueProfileRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l;
    private readonly FacilityOperationalScopeGuard _scopeGuard;
    private readonly ISiteReader _siteReader;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetVenueProfileByIdQueryHandler"/> class.
    /// </summary>
    public GetVenueProfileByIdQueryHandler(
        IVenueProfileRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper secureIds,
        ILocalizer localizer,
        FacilityOperationalScopeGuard scopeGuard,
        ISiteReader siteReader,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _secureIds = secureIds;
        _l = localizer;
        _scopeGuard = scopeGuard;
        _siteReader = siteReader;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles the <see cref="GetVenueProfileByIdQuery"/> request.
    /// </summary>
    public async Task<Result<VenueProfileResponse>> Handle(
        GetVenueProfileByIdQuery request,
        CancellationToken ct
    )
    {
        var decryptedId = _idEncryption.TryDecrypt(request.Id);
        if (decryptedId is null || decryptedId == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("venueProfile") }]
            );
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

        var dto = entity.ToResponse(_secureIds);
        var tenantId = entity.TenantId ?? _currentUser.TenantId;
        if (tenantId.HasValue && entity.SiteId != Guid.Empty)
        {
            var siteResult = await _siteReader.GetByIdAsync(tenantId.Value, entity.SiteId, ct);
            if (siteResult.IsSuccess && !string.IsNullOrWhiteSpace(siteResult.Value.Name))
            {
                dto = dto with { SiteName = siteResult.Value.Name };
            }
        }

        return dto;
    }
}
