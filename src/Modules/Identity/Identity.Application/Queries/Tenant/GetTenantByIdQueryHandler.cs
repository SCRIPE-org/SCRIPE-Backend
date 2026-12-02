using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.DTOs.Tenant;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantByIdQuery
/// </summary>
public sealed class GetTenantByIdQueryHandler
    : IRequestHandler<GetTenantByIdQuery, Result<TenantResponse>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IMapper _mapper;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly ISubscriptionPricingSummary _pricingSummary;

    /// <summary>
    /// Initializes a new instance of <see cref="GetTenantByIdQueryHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    /// <param name="pricingSummary">Provider for pricing context and currency configuration.</param>
    public GetTenantByIdQueryHandler(
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        IMapper mapper,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        ILocalizer localizer,
        ISubscriptionPricingSummary pricingSummary
    )
    {
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _mapper = mapper;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _l = localizer;
        _pricingSummary = pricingSummary;
    }

    /// <summary>
    /// Handles <see cref="GetTenantByIdQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<TenantResponse>> Handle(
        GetTenantByIdQuery request,
        CancellationToken ct
    )
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.NotFound(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
            );
        }
        var id = idDecrypted.Value;

        // Match the detailed/self permission that authorizes the API route. Using the
        // general tenants.view scope here can incorrectly reject a caller whose
        // tenants.view_details scope grants access to this tenant.
        var hasDetailsAccess =
            _currentUser.HasPermission("tenants.view_details")
            && _currentUser.CanAccessTenant(id)
            && await IsWithinPermissionScopeAsync("tenants.view_details", id, ct);
        var hasSelfAccess =
            !hasDetailsAccess
            && _currentUser.TenantId == id
            && _currentUser.HasPermission("tenants.view_self")
            && await IsWithinPermissionScopeAsync("tenants.view_self", id, ct);
        if (!hasDetailsAccess && !hasSelfAccess)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var tenant = await _tenantRepository.GetByIdAsync(
            id,
            ["ParentTenant", "ChildTenants", "AdminRoles.Admin"],
            ct
        );
        if (tenant == null || tenant.IsDeleted)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        var response = _mapper.Map<TenantResponse>(tenant);

        // Enrich with pricing data from Entitlements (via Core interface)
        var pricing = await _pricingSummary.GetForTenantAsync(tenant.Id, ct);
        if (pricing != null)
        {
            response = response with
            {
                SubscriptionCurrency = pricing.SubscriptionCurrency,
                SubscriptionAmount = pricing.TotalAmount,
                SubscriptionAmountUsd = pricing.TotalAmountUsd,
                SubscriptionBillingCycle = pricing.BillingCycle,
                SubscriptionStatus = pricing.SubscriptionStatus,
                HasOverrideAdjustments = pricing.HasOverrideAdjustments,
            };
        }

        // Enrich with primary admin email (first active admin)
        var primaryAdminEmail = tenant
            .AdminRoles.Where(ar => ar.Admin != null && !ar.Admin.IsDeleted)
            .Select(ar => ar.Admin.Email)
            .FirstOrDefault();
        if (!string.IsNullOrEmpty(primaryAdminEmail))
        {
            response = response with { AdminEmail = primaryAdminEmail };
        }

        return response;
    }

    private async Task<bool> IsWithinPermissionScopeAsync(
        string permissionCode,
        Guid tenantId,
        CancellationToken ct
    )
    {
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            permissionCode,
            ct
        );
        return accessibleTenantIds is null || accessibleTenantIds.Contains(tenantId);
    }
}
