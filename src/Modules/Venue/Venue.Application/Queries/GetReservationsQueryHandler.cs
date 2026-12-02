using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.DTOs;
using Venue.Application.Mapping;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// Handles paginated retrieval of reservations.
/// </summary>
public sealed class GetReservationsQueryHandler
    : IRequestHandler<GetReservationsQuery, Result<PagedResult<ReservationListResponse>>>
{
    private readonly IReservationRepository _repository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l;
    private readonly ISchedulableResourceRepository _resources;
    private readonly IOperationalScopeAccessResolver _scopeGuard;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetReservationsQueryHandler"/> class.
    /// </summary>
    public GetReservationsQueryHandler(
        IReservationRepository repository,
        IIdEncryptionService idEncryption,
        SecureIdMapper secureIds,
        ILocalizer localizer,
        ISchedulableResourceRepository resources,
        IOperationalScopeAccessResolver scopeGuard,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _idEncryption = idEncryption;
        _secureIds = secureIds;
        _l = localizer;
        _resources = resources;
        _scopeGuard = scopeGuard;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles the <see cref="GetReservationsQuery"/> request.
    /// </summary>
    public async Task<Result<PagedResult<ReservationListResponse>>> Handle(
        GetReservationsQuery request,
        CancellationToken ct
    )
    {
        Guid? resourceId = null;
        if (!string.IsNullOrWhiteSpace(request.ResourceId))
        {
            var decrypted = _idEncryption.TryDecrypt(request.ResourceId);
            if (decrypted is null || decrypted == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("schedulableResource") }]
                );
            }
            resourceId = decrypted.Value;
        }

        Guid? customerPartyId = null;
        if (!string.IsNullOrWhiteSpace(request.CustomerPartyId))
        {
            var decrypted = _idEncryption.TryDecrypt(request.CustomerPartyId);
            if (!decrypted.HasValue || decrypted == Guid.Empty)
            {
                if (Guid.TryParse(request.CustomerPartyId, out var parsedGuid))
                {
                    customerPartyId = parsedGuid;
                }
                else
                {
                    return Error.Validation(
                        ErrorCodes.InvalidFormat,
                        _l["entity.invalidId", new { entity = _l.Entity("party") }]
                    );
                }
            }
            else
            {
                customerPartyId = decrypted.Value;
            }
        }

        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId ?? Guid.Empty;
        IReadOnlyCollection<Guid>? allowedIds = null;
        if (tenantId != Guid.Empty)
        {
            var targets = await _resources.GetAllTargetsAsync(tenantId, ct);
            var scopeTargets = targets
                .Select(t => new OperationalScopeTarget(t.SiteId, t.FacilityId, t.ResourceId))
                .ToList();
            allowedIds = await _scopeGuard.GetAccessibleResourceIdsAsync(
                tenantId,
                scopeTargets,
                ct
            );
        }

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var (items, totalCount) = await _repository.GetPagedAsync(
            page,
            pageSize,
            resourceId,
            allowedIds,
            customerPartyId,
            ct
        );

        var dtos = items.Select(x => x.ToListResponse(_secureIds)).ToList();
        return new PagedResult<ReservationListResponse>(dtos, totalCount, page, pageSize);
    }
}
