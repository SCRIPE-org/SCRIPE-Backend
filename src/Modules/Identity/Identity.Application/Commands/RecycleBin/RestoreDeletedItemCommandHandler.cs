using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.RecycleBin;

/// <summary>
/// Handler for <see cref="RestoreDeletedItemCommand"/>.
/// Restores a single soft-deleted entity by setting IsDeleted=false.
/// </summary>
public sealed class RestoreDeletedItemCommandHandler
    : IRequestHandler<RestoreDeletedItemCommand, Result>
{
    private readonly IRecycleBinRepository _recycleBinRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IDataScopeService? _dataScopeService;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="RestoreDeletedItemCommandHandler"/> class.
    /// </summary>
    public RestoreDeletedItemCommandHandler(
        IRecycleBinRepository recycleBinRepository,
        IIdEncryptionService idEncryption,
        IAdminPermissionCache permissionCache,
        ICurrentUser currentUser,
        ILocalizer localizer,
        IDataScopeService? dataScopeService = null,
        IRlsElevationScope? rlsElevation = null
    )
    {
        _recycleBinRepository = recycleBinRepository;
        _idEncryption = idEncryption;
        _permissionCache = permissionCache;
        _currentUser = currentUser;
        _l = localizer;
        _dataScopeService = dataScopeService;
        _rlsElevation = rlsElevation;
    }

    /// <summary>
    /// Handles the restore deleted item operation.
    /// </summary>
    public async Task<Result> Handle(RestoreDeletedItemCommand request, CancellationToken ct)
    {
        var idDecrypted = _idEncryption.TryDecrypt(request.Id);
        if (idDecrypted is null || idDecrypted == Guid.Empty)
        {
            return Error.Validation(
                ErrorCodes.InvalidId,
                _l["entity.invalidId", new { entity = "" }]
            );
        }
        var id = idDecrypted.Value;

        var entityType = request.EntityType.ToLowerInvariant();
        // Restore*Async is IgnoreQueryFilters-based — every branch below scopes to the
        // caller's own tenant (null for a platform admin = unrestricted). Tenant restore has
        // no tenant to scope by and is platform-admin only. See
        // SCRIPE_System_Recovery_Master_Ledger.md NEW-P0-9.
        var callerTenantId = _currentUser.TenantId;
        var isProtected = AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser);
        if (!callerTenantId.HasValue && !isProtected)
        {
            if (_dataScopeService == null)
            {
                return AccountScopePolicyHelper.Forbidden(_l);
            }

            var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                "recycle_bin.restore",
                ct
            );
            if (accessibleTenantIds == null || accessibleTenantIds.Count == 0)
            {
                return AccountScopePolicyHelper.Forbidden(_l);
            }

            callerTenantId = accessibleTenantIds[0];
        }

        // Elevate ONLY for verified platform super-admins operating across tenants.
        using var rlsScope =
            !callerTenantId.HasValue && isProtected
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "RestoreDeletedItem.PlatformScope"
                )
                : null;

        return entityType switch
        {
            "tenant" => await RestoreTenantAsync(id, callerTenantId, isProtected, ct),
            "admin" => await RestoreAdminAsync(id, callerTenantId, ct),
            "customeraccount" => await RestoreCustomerAccountAsync(id, callerTenantId, ct),
            "role" => await RestoreRoleAsync(id, callerTenantId, ct),
            "usergroup" => await RestoreUserGroupAsync(
                id,
                request.RestoreAdmins,
                callerTenantId,
                ct
            ),
            _ => Error.Validation(
                ErrorCodes.ValidationFailed,
                _l["recycleBin.unknownEntityType", new { type = request.EntityType }]
            ),
        };
    }

    private async Task<Result> RestoreTenantAsync(
        Guid id,
        Guid? callerTenantId,
        bool isProtected,
        CancellationToken ct
    )
    {
        if (callerTenantId.HasValue || !isProtected)
            return AccountScopePolicyHelper.Forbidden(_l);

        var entity = await _recycleBinRepository.RestoreTenantAsync(id, ct);
        if (entity == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["recycleBin.notFound", new { entity = _l.Entity("tenant") }]
            );

        // Cascade-restore all child entities (admins, roles, users) and re-apply guardian flags
        await _recycleBinRepository.CascadeRestoreTenantChildrenAsync(id, ct);

        // Cascade restore affects multiple admins and roles — invalidate all
        _permissionCache.InvalidateAll();

        return Result.Success();
    }

    private async Task<Result> RestoreAdminAsync(
        Guid id,
        Guid? callerTenantId,
        CancellationToken ct
    )
    {
        var entity = await _recycleBinRepository.RestoreAdminAsync(id, callerTenantId, ct);
        if (entity == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["recycleBin.notFound", new { entity = _l.Entity("admin") }]
            );

        // Clear the empty-permission cache entry so next request loads real permissions
        _permissionCache.InvalidateAdmin(id);
        return Result.Success();
    }

    private async Task<Result> RestoreCustomerAccountAsync(
        Guid id,
        Guid? callerTenantId,
        CancellationToken ct
    )
    {
        var entity = await _recycleBinRepository.RestoreCustomerAccountAsync(
            id,
            callerTenantId,
            ct
        );
        return entity != null
            ? Result.Success()
            : Error.NotFound(
                ErrorCodes.NotFound,
                _l["recycleBin.notFound", new { entity = _l.Entity("customerAccount") }]
            );
    }

    private async Task<Result> RestoreRoleAsync(Guid id, Guid? callerTenantId, CancellationToken ct)
    {
        var entity = await _recycleBinRepository.RestoreRoleAsync(id, callerTenantId, ct);
        if (entity == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["recycleBin.notFound", new { entity = _l.Entity("role") }]
            );

        // Admins with this role need their cached permissions updated
        _permissionCache.InvalidateAll();
        return Result.Success();
    }

    private async Task<Result> RestoreUserGroupAsync(
        Guid id,
        bool restoreAdmins,
        Guid? callerTenantId,
        CancellationToken ct
    )
    {
        var entity = await _recycleBinRepository.RestoreUserGroupAsync(
            id,
            restoreAdmins,
            callerTenantId,
            ct
        );
        if (entity == null)
            return Error.NotFound(
                ErrorCodes.NotFound,
                _l["recycleBin.notFound", new { entity = _l.Entity("userGroup") }]
            );

        if (restoreAdmins)
            _permissionCache.InvalidateAll();

        return Result.Success();
    }
}
