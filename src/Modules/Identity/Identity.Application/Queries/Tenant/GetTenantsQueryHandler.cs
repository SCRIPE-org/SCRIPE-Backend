using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantsQuery - with tenant access filtering
/// </summary>
public sealed class GetTenantsQueryHandler
    : IRequestHandler<GetTenantsQuery, Result<PagedResult<TenantListResponse>>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;
    private readonly ISubscriptionPricingSummary _pricingSummary;
    private readonly ILocalizer _l;
    private readonly IOperationalScopeGrantRepository? _operationalScopeGrants;
    private readonly ITenantMembershipRepository? _tenantMemberships;
    private readonly IScopeGrantResolver? _scopeGrantResolver;

    /// <summary>
    /// Initializes a new instance of <see cref="GetTenantsQueryHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="pricingSummary">Provider for pricing context and currency configuration.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    /// <param name="operationalScopeGrants">Optional repository for tenant-context operational scope grants.</param>
    /// <param name="tenantMemberships">Optional repository for standing cross-tenant memberships.</param>
    /// <param name="scopeGrantResolver">Optional resolver for ad-hoc permission scope grants.</param>
    public GetTenantsQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        IMapper mapper,
        ISubscriptionPricingSummary pricingSummary,
        ILocalizer localizer,
        IOperationalScopeGrantRepository? operationalScopeGrants = null,
        ITenantMembershipRepository? tenantMemberships = null,
        IScopeGrantResolver? scopeGrantResolver = null
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _mapper = mapper;
        _pricingSummary = pricingSummary;
        _l = localizer;
        _operationalScopeGrants = operationalScopeGrants;
        _tenantMemberships = tenantMemberships;
        _scopeGrantResolver = scopeGrantResolver;
    }

    /// <summary>
    /// Handles <see cref="GetTenantsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PagedResult<TenantListResponse>>> Handle(
        GetTenantsQuery request,
        CancellationToken ct
    )
    {
        if (!_currentUser.HasPermission("tenants.view"))
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
        }

        IReadOnlyList<Guid>? accessibleTenantIds;
        if (!_currentUser.IsSystemProtectedAdmin && !_currentUser.ClaimTenantId.HasValue)
        {
            if (!_currentUser.Id.HasValue || _currentUser.Id.Value == Guid.Empty)
            {
                return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
            }

            var hasAllTenantsScopeGrant = false;
            if (_scopeGrantResolver is not null)
            {
                var scopeGrant = await _scopeGrantResolver.GetActiveGrantAsync(
                    _currentUser.Id.Value,
                    "tenants.view",
                    ct
                );
                hasAllTenantsScopeGrant =
                    scopeGrant is not null
                    && scopeGrant.Scope.Trim().ToLowerInvariant()
                        is "all"
                            or "global"
                            or DataScope.AllTenants;
            }

            if (hasAllTenantsScopeGrant)
            {
                accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                    "tenants.view",
                    ct
                );
            }
            else
            {
                var targetIds = new HashSet<Guid>();
                if (_operationalScopeGrants is not null)
                {
                    var grantedIds =
                        await _operationalScopeGrants.GetActiveTenantContextTargetIdsAsync(
                            _currentUser.Id.Value,
                            ct
                        );
                    targetIds.UnionWith(grantedIds);
                }

                if (_tenantMemberships is not null)
                {
                    var memberships = await _tenantMemberships.GetActiveForAdminAsync(
                        _currentUser.Id.Value,
                        ct
                    );
                    foreach (var m in memberships)
                    {
                        targetIds.Add(m.MemberTenantId);
                    }
                }

                if (targetIds.Count == 0)
                {
                    return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.forbidden"]);
                }

                accessibleTenantIds = targetIds.ToList();
            }
        }
        else
        {
            // Get accessible tenant IDs based on user's scope
            accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "tenants.view",
                ct
            );
        }

        Guid? parentId = null;
        if (!string.IsNullOrEmpty(request.ParentTenantId))
        {
            parentId = _idEncryption.TryDecrypt(request.ParentTenantId);
        }

        var (items, totalCount) =
            string.IsNullOrWhiteSpace(request.SortBy)
            && string.IsNullOrWhiteSpace(request.SortDirection)
                ? await _tenantRepository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    parentId,
                    request.Search,
                    accessibleTenantIds,
                    ct
                )
                : await _tenantRepository.GetPagedAsync(
                    request.Page,
                    request.PageSize,
                    parentId,
                    request.Search,
                    accessibleTenantIds,
                    request.SortBy,
                    request.SortDirection,
                    ct
                );

        var dtos = _mapper.Map<List<TenantListResponse>>(items);

        // Enrich with pricing data from Entitlements (batch — avoids N+1)
        var tenantIds = items.Select(t => t.Id).ToList();
        var pricingMap = await _pricingSummary.GetForTenantsAsync(tenantIds, ct);

        for (int i = 0; i < dtos.Count; i++)
        {
            var tenantId = items[i].Id;
            if (pricingMap.TryGetValue(tenantId, out var pricing))
            {
                dtos[i] = dtos[i] with
                {
                    SubscriptionCurrency = pricing.SubscriptionCurrency,
                    SubscriptionAmount = pricing.TotalAmount,
                    SubscriptionStatus = pricing.SubscriptionStatus,
                };
            }
        }

        return new PagedResult<TenantListResponse>(
            dtos,
            totalCount,
            request.Page,
            request.PageSize
        );
    }
}
