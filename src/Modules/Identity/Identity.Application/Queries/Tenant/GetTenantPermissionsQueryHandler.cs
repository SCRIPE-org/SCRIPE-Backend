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
/// Handler for GetTenantPermissionsQuery - get permissions available to a specific tenant
/// Used by RolePermissionsDialog when assigning permissions to roles
/// </summary>
public sealed class GetTenantPermissionsQueryHandler
    : IRequestHandler<GetTenantPermissionsQuery, Result<List<PermissionResponse>>>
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
    /// Initializes a new instance of <see cref="GetTenantPermissionsQueryHandler"/>.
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
    public GetTenantPermissionsQueryHandler(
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
    /// Handles <see cref="GetTenantPermissionsQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<PermissionResponse>>> Handle(
        GetTenantPermissionsQuery request,
        CancellationToken ct
    )
    {
        var decrypted = _idEncryption.TryDecrypt(request.TenantId);
        if (!decrypted.HasValue || decrypted.Value == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, _l.NotFound("tenant"));
        }
        var tenantId = decrypted.Value;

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
                "GetTenantPermissions.ReadPool"
            )
        )
        {
            permissionIds = await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                tenantId,
                ct
            );
        }
        var permissionIdSet = permissionIds.ToHashSet();

        // Get all permissions assigned to this tenant intersected with live enabled features
        var allPermissions = await _permissionRepository.GetAllAsync(ct);
        var scoped = await PermissionCatalogTenantScopeHelper.FilterForExplicitTenantAsync(
            allPermissions.Where(p => permissionIdSet.Contains(p.Id)),
            tenantId,
            _featureChecker,
            _permissionCatalog,
            ct
        );
        var tenantPermissions = scoped.ToList();

        // Apply search filter if provided
        if (!string.IsNullOrEmpty(request.Search))
        {
            var search = request.Search.ToLower();
            tenantPermissions = tenantPermissions
                .Where(p =>
                    p.PermissionCode.ToLower().Contains(search)
                    || p.Resource.ToLower().Contains(search)
                    || p.Action.ToLower().Contains(search)
                    || p.Action.ToLower().Contains(search)
                    || (p.DescriptionEn != null && p.DescriptionEn.ToLower().Contains(search))
                    || (p.DescriptionAr != null && p.DescriptionAr.ToLower().Contains(search))
                )
                .ToList();
        }

        // Map to response
        var result = tenantPermissions
            .Select(p =>
            {
                var dto = _mapper.Map<PermissionResponse>(p);
                var supportedScopes = _permissionCatalog
                    ?.GetByCode(dto.Code)
                    ?.SupportedRecordScopes;
                return supportedScopes is not null
                    ? dto with
                    {
                        SupportedRecordScopes = supportedScopes,
                    }
                    : dto;
            })
            .OrderBy(p => p.Resource)
            .ThenBy(p => p.Action)
            .ToList();

        return result;
    }
}
