using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Executes the business operations for processing the <see cref="SaveMenuOverrideCommand"/> command.
/// Integrates with atomic database tracking changes, per-tenant serialization locks, and localized response
/// localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed partial class SaveMenuOverrideCommandHandler
    : IRequestHandler<SaveMenuOverrideCommand, Result<Guid>>
{
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly INavigationCacheStampService? _navCacheStampService;
    private readonly IRlsElevationScope? _rlsElevation;

    /// <summary>
    /// Initializes a new instance of the <see cref="SaveMenuOverrideCommandHandler"/> class.
    /// </summary>
    public SaveMenuOverrideCommandHandler(
        ITenantMenuOverrideRepository overrideRepository,
        IMenuItemRepository menuItemRepository,
        ICurrentUser currentUser,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        INavigationCacheStampService? navCacheStampService = null,
        IRlsElevationScope? rlsElevation = null,
        ITenantRepository? tenantRepository = null
    )
    {
        _overrideRepository = overrideRepository;
        _menuItemRepository = menuItemRepository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _navCacheStampService = navCacheStampService;
        _rlsElevation = rlsElevation;
        _ = tenantRepository;
    }

    /// <summary>
    /// Handles the save menu override operation.
    /// </summary>
    public async Task<Result<Guid>> Handle(SaveMenuOverrideCommand request, CancellationToken ct)
    {
        // 1. Validate menu item exists
        var menuItem = await _menuItemRepository.GetByIdAsync(request.MenuItemId, ct);
        if (menuItem == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("menuItem"));

        // 2. Per-scope permission check (system protected admin bypasses)
        if (!_currentUser.IsSystemProtectedAdmin)
        {
            var requiredPermission = request.Scope switch
            {
                MenuOverrideScope.User => "menus.customize",
                MenuOverrideScope.Tenant => "menus.customize_tenant",
                _ => "menus.customize",
            };

            if (!_currentUser.HasPermission(requiredPermission))
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    _l[
                        "menu.permissionRequired",
                        new { permission = requiredPermission, scope = request.Scope }
                    ]
                );
        }

        // 3. Determine identity based on scope (auto from JWT)
        Guid? adminId = null;
        Guid? tenantId = null;

        switch (request.Scope)
        {
            case MenuOverrideScope.User:
                if (_currentUser.IsImpersonating)
                    return Error.Forbidden(
                        ErrorCodes.Forbidden,
                        _l["auth.impersonationWriteForbidden"]
                    );

                adminId = _currentUser.Id;
                if (!adminId.HasValue)
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        _l["menu.cannotDetermineAdminId"]
                    );
                tenantId = _currentUser.EffectiveTenantId;
                break;

            case MenuOverrideScope.Tenant:
                tenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;
                if (!tenantId.HasValue)
                    return Error.Validation(ErrorCodes.ValidationFailed, _l["menu.tenantRequired"]);
                break;

            default:
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    _l["menu.invalidScope", new { scope = request.Scope }]
                );
        }

        // 4. Handle parent override sentinel:
        // Guid.Empty = "move to root" (clear parent) — store null in DB
        // null = "don't override parent" (keep current/base value)
        // valid Guid = reparent to that ID
        Guid? parentOverride = request.ParentMenuItemIdOverride;

        if (parentOverride is Guid targetParentId && targetParentId != Guid.Empty)
        {
            if (targetParentId == request.MenuItemId)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "A menu item override cannot reference itself as its parent."
                );
            }

            var parentMenuItem = await _menuItemRepository.GetByIdAsync(targetParentId, ct);
            if (parentMenuItem == null || parentMenuItem.IsDeleted)
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Target parent menu item does not exist."
                );
            }
        }

        var result = _unitOfWork.HasActiveTransaction
            ? await ExecuteWithHierarchyLockAsync(request, parentOverride, adminId, tenantId, ct)
            : await _unitOfWork.ExecuteInTransactionAsync(
                txCt =>
                    ExecuteWithHierarchyLockAsync(request, parentOverride, adminId, tenantId, txCt),
                ct
            );

        if (result.IsSuccess)
        {
            await BumpNavStampAsync(request.Scope, adminId, tenantId, ct);
        }

        return result;
    }

    private Task BumpNavStampAsync(
        MenuOverrideScope scope,
        Guid? adminId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (_navCacheStampService is null)
            return Task.CompletedTask;

        if (scope == MenuOverrideScope.User && adminId.HasValue)
            return _navCacheStampService.BumpUserAsync(adminId.Value, ct);

        if (scope == MenuOverrideScope.Tenant && tenantId.HasValue)
            return _navCacheStampService.BumpTenantAsync(tenantId.Value, ct);

        return _navCacheStampService.BumpGlobalAsync(ct);
    }

    private async Task<Result<Guid>> ExecuteWithHierarchyLockAsync(
        SaveMenuOverrideCommand request,
        Guid? parentOverride,
        Guid? adminId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        // Canonical lock ordering prevents deadlocks: platform-user lock ('p') always precedes
        // tenant hierarchy lock ('t') whenever an in-tenant User save can retire legacy unscoped rows.
        IAsyncDisposable? personalLock = null;
        IAsyncDisposable? primaryLock = null;
        var personalTransferred = false;
        var primaryTransferred = false;
        try
        {
            if (request.Scope == MenuOverrideScope.User && adminId.HasValue && tenantId.HasValue)
            {
                personalLock = await _overrideRepository.AcquireHierarchyLockAsync(
                    null,
                    adminId.Value,
                    ct
                );
                if (personalLock is not null)
                {
                    personalTransferred = _unitOfWork.TryDeferDisposalUntilTransactionEnd(
                        personalLock
                    );
                }
            }

            primaryLock = await _overrideRepository.AcquireHierarchyLockAsync(
                tenantId,
                adminId,
                ct
            );
            if (primaryLock is not null)
            {
                primaryTransferred = _unitOfWork.TryDeferDisposalUntilTransactionEnd(primaryLock);
            }

            return await ValidateAndPersistOverrideAsync(
                request,
                parentOverride,
                adminId,
                tenantId,
                ct
            );
        }
        finally
        {
            if (primaryLock is not null && !primaryTransferred)
            {
                await primaryLock.DisposeAsync();
            }

            if (personalLock is not null && !personalTransferred)
            {
                await personalLock.DisposeAsync();
            }
        }
    }
}
