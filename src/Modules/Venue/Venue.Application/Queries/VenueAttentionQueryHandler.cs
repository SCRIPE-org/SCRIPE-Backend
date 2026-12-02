using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Primitives;
using Microsoft.Extensions.Logging;
using Venue.Application.DTOs;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// RSB attention projection handler. Scope is resolved before the RSB repository counts or pages
/// candidates; it is never a post-page visibility filter.
/// </summary>
public sealed class VenueAttentionQueryHandler
    : IRequestHandler<GetVenueAttentionSignalsQuery, Result<VenueAttentionPageResponse>>
{
    private readonly ISchedulableResourceRepository _resources;
    private readonly IFacilityResourceProfileReader _profiles;
    private readonly IOperationalScopeAccessResolver _scope;
    private readonly IVenueAttentionRepository _attention;
    private readonly ICurrentUser _currentUser;
    private readonly IIdEncryptionService _ids;
    private readonly ILogger<VenueAttentionQueryHandler> _logger;

    /// <summary>
    /// Initializes a new instance of <see cref="VenueAttentionQueryHandler"/>.
    /// </summary>
    public VenueAttentionQueryHandler(
        ISchedulableResourceRepository resources,
        IFacilityResourceProfileReader profiles,
        IOperationalScopeAccessResolver scope,
        IVenueAttentionRepository attention,
        ICurrentUser currentUser,
        IIdEncryptionService ids,
        ILogger<VenueAttentionQueryHandler> logger
    )
    {
        _resources = resources;
        _profiles = profiles;
        _scope = scope;
        _attention = attention;
        _currentUser = currentUser;
        _ids = ids;
        _logger = logger;
    }

    /// <summary>
    /// Retrieves a paginated, scope-filtered list of venue operational attention signals.
    /// </summary>
    public async Task<Result<VenueAttentionPageResponse>> Handle(
        GetVenueAttentionSignalsQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.EffectiveTenantId.HasValue)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, "A tenant context is required.");
        }

        var kinds = ResolveVisibleKinds(request.Kind);
        if (kinds.Count == 0)
        {
            return Empty(request, DateTime.UtcNow);
        }

        var tenantId = _currentUser.EffectiveTenantId.Value;
        var profileIds = await _resources.GetFacilityResourceProfileIdsAsync(ct);
        var profileTargets = await _profiles.GetOperationalScopeTargetsAsync(
            tenantId,
            profileIds,
            ct
        );
        var allowedProfileIds = await _scope.GetAccessibleResourceIdsAsync(
            tenantId,
            profileTargets
                .Select(target => new OperationalScopeTarget(
                    target.SiteId,
                    target.FacilityId,
                    target.FacilityResourceProfileId
                ))
                .ToArray(),
            ct
        );

        var asOfUtc = DateTime.UtcNow;
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var signals = await _attention.GetPagedAsync(
            allowedProfileIds,
            kinds,
            asOfUtc,
            page,
            pageSize,
            ct
        );
        var response = new VenueAttentionPageResponse(
            signals.Items.Select(Map).ToList(),
            signals.TotalCount,
            page,
            pageSize,
            asOfUtc
        );

        _logger.LogInformation(
            "Venue attention query completed for tenant {TenantId}: scopedProfiles={ScopedProfileCount}, total={TotalCount}, returned={ReturnedCount}, kinds={Kinds}",
            tenantId,
            allowedProfileIds.Count,
            response.TotalCount,
            response.Items.Count,
            string.Join(',', kinds)
        );
        return response;
    }

    private IReadOnlyList<VenueAttentionSignalKind> ResolveVisibleKinds(string? requestedKind)
    {
        var all = new List<VenueAttentionSignalKind>();
        if (
            _currentUser.HasPermission("schedulable-resources.view")
            && _currentUser.HasPermission("availability-calendars.view")
        )
        {
            all.Add(VenueAttentionSignalKind.PublishedResourceWithoutUsableBaseCalendar);
        }
        if (
            _currentUser.HasPermission("reservations.view")
            && _currentUser.HasPermission("blackouts.view")
        )
        {
            all.Add(VenueAttentionSignalKind.HardBlackoutOverlapsLiveAllocation);
        }
        if (
            _currentUser.HasPermission("reservations.view")
            && _currentUser.HasPermission("maintenance-blocks.view")
        )
        {
            all.Add(VenueAttentionSignalKind.HardMaintenanceBlockOverlapsLiveAllocation);
        }

        if (string.IsNullOrWhiteSpace(requestedKind))
            return all;
        return
            Enum.TryParse<VenueAttentionSignalKind>(
                requestedKind,
                ignoreCase: true,
                out var requested
            ) && all.Contains(requested)
            ? [requested]
            : [];
    }

    private VenueAttentionPageResponse Empty(
        GetVenueAttentionSignalsQuery request,
        DateTime asOfUtc
    ) => new([], 0, Math.Max(1, request.Page), Math.Clamp(request.PageSize, 1, 100), asOfUtc);

    private VenueAttentionSignalResponse Map(VenueAttentionSignalProjection signal) =>
        new(
            signal.Kind.ToString(),
            signal.Severity.ToString(),
            _ids.Encrypt(signal.ResourceId),
            signal.ResourceName,
            signal.ReservationId.HasValue ? _ids.Encrypt(signal.ReservationId.Value) : null,
            signal.BlockId.HasValue ? _ids.Encrypt(signal.BlockId.Value) : null,
            signal.StartUtc,
            signal.EndUtc,
            signal.OccurredAtUtc
        );
}
