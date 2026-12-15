using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Application.RowLevelSecurity;
using Core.Domain.Abstractions;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Executes the business operations for processing the <see cref="SaveMenuOverrideCommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class SaveMenuOverrideCommandHandler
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
        IRlsElevationScope? rlsElevation = null
    )
    {
        _overrideRepository = overrideRepository;
        _menuItemRepository = menuItemRepository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _navCacheStampService = navCacheStampService;
        _rlsElevation = rlsElevation;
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
        var orderOverride = request.OrderOverride;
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

        if (
            await MenuOverrideResolutionHelper.WouldCreateParentCycleAsync(
                _menuItemRepository,
                _overrideRepository,
                request.MenuItemId,
                parentOverride,
                request.Scope,
                adminId,
                tenantId,
                ct
            )
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Circular parent menu override hierarchy detected."
            );
        }

        // Note: User scope CAN set order/parent overrides (personal DnD)
        // The scope only affects who the override applies to, not which fields.

        // Retire any legacy tenant-less personal override when re-saving in an explicit tenant context.
        TenantMenuOverride? legacyPersonalToRetire = null;
        if (request.Scope == MenuOverrideScope.User && tenantId.HasValue && adminId.HasValue)
        {
            using var rlsScope = _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "SaveMenuOverrideCommandHandler.LookupLegacyPersonalOverride"
            );
            legacyPersonalToRetire =
                await _overrideRepository.FindLegacyUnscopedUserOverrideByKeyAsync(
                    request.MenuItemId,
                    adminId.Value,
                    ct
                );
        }

        // 5. Try to find existing override (upsert)
        var existing = await _overrideRepository.FindByKeyAsync(
            request.MenuItemId,
            tenantId,
            adminId,
            ct
        );

        if (existing != null)
        {
            // Update existing override (or resurrect if soft-deleted)
            existing.IsDeleted = false; // Resurrect if soft-deleted
            existing.DeletedAt = null; // Clear stale deletion metadata
            existing.DeletedBy = null;
            existing.Scope = request.Scope;
            existing.NameEnOverride = request.NameEnOverride;
            existing.NameArOverride = request.NameArOverride;
            existing.OrderOverride = orderOverride;
            // Guid.Empty sentinel → store Guid.Empty in DB (signals "override parent to root")
            existing.ParentMenuItemIdOverride = parentOverride;
            existing.IsHidden = request.IsHidden;
            existing.TenantId = tenantId;
            existing.ModifiedAt = DateTime.UtcNow;
            existing.AdvanceRowVersion();

            _overrideRepository.Update(existing);
            if (legacyPersonalToRetire is not null)
            {
                _overrideRepository.Delete(legacyPersonalToRetire);
            }

            using (
                var rlsScope = legacyPersonalToRetire is not null
                    ? _rlsElevation?.Begin(
                        RlsElevationReason.PlatformCrossTenant,
                        "SaveMenuOverrideCommandHandler.RetireLegacyPersonalOverride"
                    )
                    : null
            )
            {
                await _unitOfWork.SaveChangesAsync(ct);
            }

            await BumpNavStampAsync(request.Scope, adminId, tenantId, ct);
            return existing.Id;
        }

        // 6. Create new override
        var newOverride = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = request.MenuItemId,
            TenantId = tenantId,
            AdminId = adminId,
            Scope = request.Scope,
            NameEnOverride = request.NameEnOverride,
            NameArOverride = request.NameArOverride,
            OrderOverride = orderOverride,
            ParentMenuItemIdOverride = parentOverride,
            IsHidden = request.IsHidden,
            CreatedAt = DateTime.UtcNow,
        };

        await _overrideRepository.AddAsync(newOverride, ct);
        if (legacyPersonalToRetire is not null)
        {
            _overrideRepository.Delete(legacyPersonalToRetire);
        }

        using (
            var rlsScope = legacyPersonalToRetire is not null
                ? _rlsElevation?.Begin(
                    RlsElevationReason.PlatformCrossTenant,
                    "SaveMenuOverrideCommandHandler.RetireLegacyPersonalOverride"
                )
                : null
        )
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }

        await BumpNavStampAsync(request.Scope, adminId, tenantId, ct);
        return newOverride.Id;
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
}
