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
/// Handler for <see cref="BulkRestoreDeletedItemsCommand"/>.
/// Restores multiple soft-deleted entities and returns the count of items successfully restored.
/// </summary>
public sealed class BulkRestoreDeletedItemsCommandHandler
    : IRequestHandler<BulkRestoreDeletedItemsCommand, Result<int>>
{
    private readonly IRecycleBinRepository _recycleBinRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;
    private readonly IDataScopeService? _dataScopeService;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="BulkRestoreDeletedItemsCommandHandler"/> class.
    /// </summary>
    public BulkRestoreDeletedItemsCommandHandler(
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
    /// Handles the bulk restore deleted items operation.
    /// </summary>
    public async Task<Result<int>> Handle(
        BulkRestoreDeletedItemsCommand request,
        CancellationToken ct
    )
    {
        if (request.Items == null || request.Items.Count == 0)
            return Error.Validation(ErrorCodes.ValidationFailed, _l["recycleBin.noItems"]);

        int restoredCount = 0;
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
                    "BulkRestoreDeletedItems.PlatformScope"
                )
                : null;

        foreach (var item in request.Items)
        {
            var idOrNull = _idEncryption.TryDecrypt(item.Id);
            if (idOrNull is null || idOrNull == Guid.Empty)
                continue; // Skip invalid IDs
            var id = idOrNull.Value;

            var entityType = item.EntityType.ToLowerInvariant();
            var result = entityType switch
            {
                "tenant" => await RestoreTenantWithCascadeAsync(
                    id,
                    callerTenantId,
                    isProtected,
                    ct
                ),
                "admin" => await RestoreAsync(() =>
                    _recycleBinRepository.RestoreAdminAsync(id, callerTenantId, ct)
                ),
                "customeraccount" => await RestoreAsync(() =>
                    _recycleBinRepository.RestoreCustomerAccountAsync(id, callerTenantId, ct)
                ),
                "role" => await RestoreAsync(() =>
                    _recycleBinRepository.RestoreRoleAsync(id, callerTenantId, ct)
                ),
                "usergroup" => await RestoreUserGroupAsync(
                    id,
                    item.RestoreAdmins,
                    callerTenantId,
                    ct
                ),
                _ => false,
            };

            if (result)
                restoredCount++;
        }

        // Invalidate all caches — bulk restore can affect admins and roles
        if (restoredCount > 0)
        {
            _permissionCache.InvalidateAll();
        }

        return restoredCount;
    }

    private static async Task<bool> RestoreAsync<T>(Func<Task<T?>> restoreFunc)
    {
        var entity = await restoreFunc();
        return entity != null;
    }

    private async Task<bool> RestoreTenantWithCascadeAsync(
        Guid id,
        Guid? callerTenantId,
        bool isProtected,
        CancellationToken ct
    )
    {
        if (callerTenantId.HasValue || !isProtected)
            return false; // System-protected platform admin only — see class remarks.

        var tenant = await _recycleBinRepository.RestoreTenantAsync(id, ct);
        if (tenant == null)
            return false;

        // Cascade-restore all child entities and re-apply guardian flags
        await _recycleBinRepository.CascadeRestoreTenantChildrenAsync(id, ct);
        return true;
    }

    private async Task<bool> RestoreUserGroupAsync(
        Guid id,
        bool restoreAdmins,
        Guid? callerTenantId,
        CancellationToken ct
    )
    {
        var userGroup = await _recycleBinRepository.RestoreUserGroupAsync(
            id,
            restoreAdmins,
            callerTenantId,
            ct
        );
        return userGroup != null;
    }
}
