using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.DTOs.Permission;
using Identity.Application.Queries.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetTenantPermissionsGroupedQuery.
/// Returns permissions for a specific tenant grouped by Module → Category (backend side).
/// Eliminates client-side useMemo+reduce grouping in RolePermissionsDialog.
/// Reuses BuildModuleGroups() from GetGroupedPermissionsQueryHandler for consistent grouping logic.
/// </summary>
public sealed class GetTenantPermissionsGroupedQueryHandler
    : IRequestHandler<GetTenantPermissionsGroupedQuery, Result<List<PermissionModuleGroup>>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly IPermissionRepository _permissionRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IDataScopeService _dataScopeService;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="GetTenantPermissionsGroupedQueryHandler"/>.
    /// </summary>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="tenantPermissionRepository">Repository for querying tenant-scoped permission pools.</param>
    /// <param name="permissionRepository">Repository for querying permission definitions.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="dataScopeService">Service for resolving tenant and hierarchical data scoping boundaries.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    /// <param name="featureChecker">Live tenant feature flag evaluator.</param>
    /// <param name="permissionCatalog">In-memory permission definition catalog for multi-feature gates.</param>
    /// <param name="rlsElevation">Optional RLS elevation scope for authorized cross-tenant inspection.</param>
    public GetTenantPermissionsGroupedQueryHandler(
        ITenantRepository tenantRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        IPermissionRepository permissionRepository,
        IIdEncryptionService idEncryption,
        IDataScopeService dataScopeService,
        ICurrentUser currentUser,
        IMapper mapper,
        ILocalizer localizer,
        IFeatureChecker? featureChecker = null,
        IPermissionCatalogCache? permissionCatalog = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _tenantRepository = tenantRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _permissionRepository = permissionRepository;
        _idEncryption = idEncryption;
        _dataScopeService = dataScopeService;
        _currentUser = currentUser;
        _mapper = mapper;
        _l = localizer;
        _featureChecker = featureChecker;
        _permissionCatalog = permissionCatalog;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Handles <see cref="GetTenantPermissionsGroupedQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<PermissionModuleGroup>>> Handle(
        GetTenantPermissionsGroupedQuery request,
        CancellationToken ct
    )
    {
        // Resolve tenant ID — supports both encrypted IDs and raw GUIDs
        var decrypted = _idEncryption.TryDecrypt(request.TenantId);
        Guid tenantId;
        if (decrypted.HasValue && decrypted.Value != Guid.Empty)
        {
            tenantId = decrypted.Value;
        }
        else if (Guid.TryParse(request.TenantId, out var rawGuid))
        {
            tenantId = rawGuid;
        }
        else
        {
            return Error.Validation(ErrorCodes.InvalidId, _l.NotFound("tenant"));
        }

        if (!_currentUser.HasPermission("tenants.view") || !_currentUser.CanAccessTenant(tenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Verify tenant exists
        var tenant = await _tenantRepository.GetByIdAsync(tenantId, ct);
        if (tenant == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Check data scope access
        var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
            "tenants.view",
            ct
        );
        if (accessibleTenantIds != null && !accessibleTenantIds.Contains(tenantId))
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
        }

        // Get permissions assigned to this tenant (authorized via tenants.view + CanAccessTenant + DataScope above)
        IReadOnlyList<Guid> permissionIds;
        using (
            _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "GetTenantPermissionsGrouped.ReadPool"
            )
        )
        {
            permissionIds = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                tenantId,
                ct
            );
        }
        var permissionIdSet = permissionIds.ToHashSet();

        // Filter the full catalog down to this tenant's assigned pool intersected with live features
        var allPermissions = await _permissionRepository.GetAllAsync(ct);
        IEnumerable<Identity.Domain.Entities.Permission> tenantPermissions =
            await PermissionCatalogTenantScopeHelper.FilterForExplicitTenantAsync(
                allPermissions.Where(p => permissionIdSet.Contains(p.Id)),
                tenantId,
                _featureChecker,
                _permissionCatalog,
                ct
            );

        // Apply optional search filter
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var q = request.Search.Trim();
            tenantPermissions = tenantPermissions.Where(p =>
                (p.Resource?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (p.Action?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (p.NameEn?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
                || (p.PermissionCode?.Contains(q, StringComparison.OrdinalIgnoreCase) == true)
            );
        }

        // Reuse the shared grouping logic — consistent with all other grouped endpoints
        var grouped = GetGroupedPermissionsQueryHandler.BuildModuleGroups(
            tenantPermissions,
            _mapper
        );
        return grouped;
    }
}
