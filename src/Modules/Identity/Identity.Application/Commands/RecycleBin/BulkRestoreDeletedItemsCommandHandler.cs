using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.RecycleBin;

/// <summary>
/// Command payload record used to execute state changes for bulk restore deleted items command.
/// Contains fields such as RequiredFeatureName, EntityType.
/// </summary>
public sealed record BulkRestoreDeletedItemsCommand(List<BulkRestoreItem> Items)
    : ICommand<int>,
        IRequireFeature,
        Core.Application.Idempotency.IIdempotentCommand
{
    public string? IdempotencyKey { get; init; } =
        Core.Application.Idempotency.IdempotencyContext.ResolveAmbientKey();
    public string RequiredFeatureName => "Identity.RecycleBin.Enabled";
}

/// <summary>
/// Defines utility methods and parameters for the Bulk Restore Item component within the identity, billing, or system layers.
/// </summary>
public sealed record BulkRestoreItem(string EntityType, string Id, bool RestoreAdmins = false);

/// <summary>
/// Handler for BulkRestoreDeletedItemsCommand.
/// Restores multiple soft-deleted entities, returns the count of items successfully restored.
/// </summary>
public sealed class BulkRestoreDeletedItemsCommandHandler
    : IRequestHandler<BulkRestoreDeletedItemsCommand, Result<int>>
{
    private readonly IRecycleBinRepository _recycleBinRepository;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IAdminPermissionCache _permissionCache;
    private readonly ICurrentUser _currentUser;
    private readonly ILocalizer _l;

    public BulkRestoreDeletedItemsCommandHandler(
        IRecycleBinRepository recycleBinRepository,
        IIdEncryptionService idEncryption,
        IAdminPermissionCache permissionCache,
        ICurrentUser currentUser,
        ILocalizer localizer
    )
    {
        _recycleBinRepository = recycleBinRepository;
        _idEncryption = idEncryption;
        _permissionCache = permissionCache;
        _currentUser = currentUser;
        _l = localizer;
    }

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

        foreach (var item in request.Items)
        {
            var idOrNull = _idEncryption.TryDecrypt(item.Id);
            if (idOrNull is null || idOrNull == Guid.Empty)
                continue; // Skip invalid IDs
            var id = idOrNull.Value;

            var entityType = item.EntityType.ToLowerInvariant();
            var result = entityType switch
            {
                "tenant" => await RestoreTenantWithCascadeAsync(id, callerTenantId, ct),
                "admin" => await RestoreAsync(() =>
                    _recycleBinRepository.RestoreAdminAsync(id, callerTenantId, ct)
                ),
                "user" => await RestoreAsync(() =>
                    _recycleBinRepository.RestoreUserAsync(id, callerTenantId, ct)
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
        CancellationToken ct
    )
    {
        if (callerTenantId.HasValue)
            return false; // Platform-admin only — see class remarks.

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
