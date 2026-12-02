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
/// Handler for GetSchedulableResourcesQuery.
/// </summary>
public sealed class GetSchedulableResourcesQueryHandler
    : IRequestHandler<
        GetSchedulableResourcesQuery,
        Result<PagedResult<SchedulableResourceListResponse>>
    >
{
    /// <summary>
    /// Maximum number of facility resource profile filter identifiers allowed per query.
    /// </summary>
    public const int MaxFacilityResourceProfileFilters = 100;

    private readonly ISchedulableResourceRepository _repository;
    private readonly IIdEncryptionService _ids;
    private readonly SecureIdMapper _secureIds;
    private readonly ILocalizer _l;
    private readonly IOperationalScopeAccessResolver _scopeGuard;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of the <see cref="GetSchedulableResourcesQueryHandler"/> class.
    /// </summary>
    public GetSchedulableResourcesQueryHandler(
        ISchedulableResourceRepository repository,
        IIdEncryptionService ids,
        SecureIdMapper secureIds,
        ILocalizer localizer,
        IOperationalScopeAccessResolver scopeGuard,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _ids = ids;
        _secureIds = secureIds;
        _l = localizer;
        _scopeGuard = scopeGuard;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles the <see cref="GetSchedulableResourcesQuery"/> request.
    /// </summary>
    public async Task<Result<PagedResult<SchedulableResourceListResponse>>> Handle(
        GetSchedulableResourcesQuery request,
        CancellationToken ct
    )
    {
        var publicProfileIds =
            request
                .FacilityResourceProfileIds?.Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToArray()
            ?? [];

        if (publicProfileIds.Length > MaxFacilityResourceProfileFilters)
        {
            return Error.Validation(
                ErrorCodes.Range,
                _l["schedulableResource.profileFilterBounds"]
            );
        }

        var profileIds = new List<Guid>(publicProfileIds.Length);
        foreach (var publicId in publicProfileIds)
        {
            var profileId = _ids.TryDecrypt(publicId);
            if (!profileId.HasValue || profileId.Value == Guid.Empty)
            {
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["schedulableResource.profileFilterInvalid"]
                );
            }

            profileIds.Add(profileId.Value);
        }

        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId ?? Guid.Empty;
        IReadOnlyCollection<Guid>? allowedIds = null;
        if (tenantId != Guid.Empty)
        {
            var targets = await _repository.GetAllTargetsAsync(tenantId, ct);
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

        var (items, totalCount) =
            string.IsNullOrWhiteSpace(request.SortBy)
            && string.IsNullOrWhiteSpace(request.SortDirection)
                ? await _repository.GetPagedAsync(
                    page,
                    pageSize,
                    request.Search,
                    profileIds,
                    allowedIds,
                    ct
                )
                : await _repository.GetPagedAsync(
                    page,
                    pageSize,
                    request.Search,
                    profileIds,
                    allowedIds,
                    request.SortBy,
                    request.SortDirection,
                    ct
                );

        var dtos = items.Select(x => x.ToListResponse(_secureIds)).ToList();
        return new PagedResult<SchedulableResourceListResponse>(dtos, totalCount, page, pageSize);
    }
}
