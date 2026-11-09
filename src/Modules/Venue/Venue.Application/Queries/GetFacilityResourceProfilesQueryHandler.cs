using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Venue.Application.Authorization;
using Venue.Application.DTOs;
using Venue.Domain.Interfaces;

namespace Venue.Application.Queries;

/// <summary>
/// Handler for GetFacilityResourceProfilesQuery
/// </summary>
public sealed class GetFacilityResourceProfilesQueryHandler
    : IRequestHandler<
        GetFacilityResourceProfilesQuery,
        Result<PagedResult<FacilityResourceProfileListResponse>>
    >
{
    private readonly IFacilityResourceProfileRepository _repository;
    private readonly IMapper _mapper;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ILocalizer _l;
    private readonly IOperationalScopeAccessResolver _scope;
    private readonly ICurrentUser _currentUser;

    public GetFacilityResourceProfilesQueryHandler(
        IFacilityResourceProfileRepository repository,
        IMapper mapper,
        IIdEncryptionService idEncryption,
        ILocalizer localizer,
        IOperationalScopeAccessResolver scope,
        ICurrentUser currentUser
    )
    {
        _repository = repository;
        _mapper = mapper;
        _idEncryption = idEncryption;
        _l = localizer;
        _scope = scope;
        _currentUser = currentUser;
    }

    public async Task<Result<PagedResult<FacilityResourceProfileListResponse>>> Handle(
        GetFacilityResourceProfilesQuery request,
        CancellationToken ct
    )
    {
        Guid? facilityId = null;
        if (!string.IsNullOrWhiteSpace(request.FacilityId))
        {
            facilityId = _idEncryption.TryDecrypt(request.FacilityId);
            if (!facilityId.HasValue)
                return Error.Validation(
                    ErrorCodes.InvalidFormat,
                    _l["entity.invalidId", new { entity = _l.Entity("facility") }]
                );
        }

        var tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId ?? Guid.Empty;
        IReadOnlyCollection<Guid>? allowedResourceIds = null;
        if (tenantId != Guid.Empty)
        {
            var targetTuples = await _repository.GetAllTargetsAsync(tenantId, ct);
            var targets = targetTuples
                .Select(t => new OperationalScopeTarget(t.SiteId, t.FacilityId, t.ResourceId))
                .ToList();
            allowedResourceIds = await _scope.GetAccessibleResourceIdsAsync(tenantId, targets, ct);
        }

        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);

        var (items, totalCount) = await _repository.GetPagedAsync(
            page,
            pageSize,
            request.Search,
            facilityId,
            allowedResourceIds,
            ct
        );

        var dtos = _mapper.Map<List<FacilityResourceProfileListResponse>>(items);
        return new PagedResult<FacilityResourceProfileListResponse>(
            dtos,
            totalCount,
            page,
            pageSize
        );
    }
}
