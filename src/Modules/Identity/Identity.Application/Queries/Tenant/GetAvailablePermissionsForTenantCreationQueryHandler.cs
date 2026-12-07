using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Permission;
using Identity.Domain.Interfaces;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetAvailablePermissionsForTenantCreationQuery
/// Returns permissions that can be assigned when creating a child tenant
/// </summary>
public sealed class GetAvailablePermissionsForTenantCreationQueryHandler
    : IRequestHandler<
        GetAvailablePermissionsForTenantCreationQuery,
        Result<List<PermissionResponse>>
    >
{
    private readonly IPermissionRepository _permissionRepository;
    private readonly ITenantPermissionRepository _tenantPermissionRepository;
    private readonly ITenantRepository _tenantRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of <see cref="GetAvailablePermissionsForTenantCreationQueryHandler"/>.
    /// </summary>
    /// <param name="permissionRepository">Repository for querying permission definitions.</param>
    /// <param name="tenantPermissionRepository">Repository for querying tenant-scoped permission pools.</param>
    /// <param name="tenantRepository">Repository for querying tenant aggregates and hierarchy relationships.</param>
    /// <param name="idEncryption">Service for encrypting and decrypting external entity identifiers.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    /// <param name="rlsElevation">Optional RLS elevation scope for verified parent/home tenant permission pool lookups.</param>
    public GetAvailablePermissionsForTenantCreationQueryHandler(
        IPermissionRepository permissionRepository,
        ITenantPermissionRepository tenantPermissionRepository,
        ITenantRepository tenantRepository,
        IIdEncryptionService idEncryption,
        ICurrentUser currentUser,
        IMapper mapper,
        ILocalizer localizer,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _permissionRepository = permissionRepository;
        _tenantPermissionRepository = tenantPermissionRepository;
        _tenantRepository = tenantRepository;
        _idEncryption = idEncryption;
        _currentUser = currentUser;
        _mapper = mapper;
        _l = localizer;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Handles <see cref="GetAvailablePermissionsForTenantCreationQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="cancellationToken">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<List<PermissionResponse>>> Handle(
        GetAvailablePermissionsForTenantCreationQuery request,
        CancellationToken cancellationToken
    )
    {
        // Get all permissions
        var allPermissions = await _permissionRepository.GetAllAsync(cancellationToken);

        List<Identity.Domain.Entities.Permission> availablePermissions;

        // Determine available permissions based on context
        if (!string.IsNullOrEmpty(request.ParentTenantId))
        {
            // Creating child of specific parent - use parent's permissions
            var parentIdDecrypted = _idEncryption.TryDecrypt(request.ParentTenantId);
            if (parentIdDecrypted is null)
            {
                return Error.NotFound(
                    ErrorCodes.InvalidId,
                    _l["entity.invalidId", new { entity = _l.Entity("tenant") }]
                );
            }
            var parentId = parentIdDecrypted.Value;
            var parent = await _tenantRepository.GetByIdAsync(parentId, cancellationToken);
            if (parent == null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            if (!_currentUser.CanAccessTenant(parentId))
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("tenant"));
            }

            // Get parent's available permission IDs (authorized via CanAccessTenant above)
            IReadOnlyList<Guid> parentPermissionIds;
            using (
                _rlsElevation?.Begin(
                    RlsElevationReason.IdentityResolution,
                    "GetAvailablePermissionsForTenantCreation.ParentPool"
                )
            )
            {
                parentPermissionIds =
                    await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                        parentId,
                        cancellationToken
                    );
            }
            var parentPermissionSet = parentPermissionIds.ToHashSet();

            availablePermissions = allPermissions
                .Where(p => parentPermissionSet.Contains(p.Id))
                .ToList();
        }
        else if (_currentUser.ClaimTenantId.HasValue)
        {
            // Tenant admin creating root child - use their HOME tenant's permissions
            // (ClaimTenantId, not TenantId which could be drilled-down context)
            IReadOnlyList<Guid> currentTenantPermissionIds;
            using (
                _rlsElevation?.Begin(
                    RlsElevationReason.IdentityResolution,
                    "GetAvailablePermissionsForTenantCreation.HomePool"
                )
            )
            {
                currentTenantPermissionIds =
                    await _tenantPermissionRepository.GetPermissionIdsForTenantAsync(
                        _currentUser.ClaimTenantId.Value,
                        cancellationToken
                    );
            }
            var tenantPermissionSet = currentTenantPermissionIds.ToHashSet();

            availablePermissions = allPermissions
                .Where(p => tenantPermissionSet.Contains(p.Id))
                .ToList();
        }
        else
        {
            // System admin creating root tenant - all permissions available
            availablePermissions = allPermissions.ToList();
        }

        // Apply search filter if provided
        if (!string.IsNullOrEmpty(request.Search))
        {
            var search = request.Search.ToLower();
            availablePermissions = availablePermissions
                .Where(p =>
                    p.PermissionCode.ToLower().Contains(search)
                    || p.Resource.ToLower().Contains(search)
                    || p.Action.ToLower().Contains(search)
                    || (p.DescriptionEn != null && p.DescriptionEn.ToLower().Contains(search))
                    || (p.DescriptionAr != null && p.DescriptionAr.ToLower().Contains(search))
                )
                .ToList();
        }

        // Map to response with encrypted IDs
        var result = availablePermissions
            .Select(p => _mapper.Map<PermissionResponse>(p))
            .OrderBy(p => p.Resource)
            .ThenBy(p => p.Action)
            .ToList();

        return result;
    }
}
