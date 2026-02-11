using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

public sealed class SaveMenuOverrideCommandHandler : ICommandHandler<SaveMenuOverrideCommand, Guid>
{
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public SaveMenuOverrideCommandHandler(
        ITenantMenuOverrideRepository overrideRepository,
        IMenuItemRepository menuItemRepository,
        ICurrentUser currentUser,
        IUnitOfWork unitOfWork
    )
    {
        _overrideRepository = overrideRepository;
        _menuItemRepository = menuItemRepository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<Guid>> Handle(SaveMenuOverrideCommand request, CancellationToken ct)
    {
        // 1. Validate menu item exists
        var menuItem = await _menuItemRepository.GetByIdAsync(request.MenuItemId, ct);
        if (menuItem == null)
            return Error.NotFound("MenuItem", request.MenuItemId);

        // 2. Per-scope permission check (super admins bypass)
        if (!_currentUser.IsSuperAdmin)
        {
            var requiredPermission = request.Scope switch
            {
                MenuOverrideScope.User => "menus.customize",
                MenuOverrideScope.Tenant => "menus.customize_tenant",
                MenuOverrideScope.TenantAndChildren => "menus.customize_global",
                _ => "menus.customize",
            };

            if (!_currentUser.HasPermission(requiredPermission))
                return Error.Forbidden(
                    $"Permission '{requiredPermission}' is required for {request.Scope} scope"
                );
        }

        // 3. Auto-populate identity from current user based on scope
        //    Super admins have no TenantId, so:
        //    - Tenant scope → falls back to User scope (personal override)
        //    - TenantAndChildren scope → stored as global (both IDs null = applies to everyone)
        Guid? adminId = null;
        Guid? tenantId = null;
        var effectiveScope = request.Scope;

        switch (request.Scope)
        {
            case MenuOverrideScope.User:
                adminId = request.AdminId ?? _currentUser.Id;
                if (!adminId.HasValue)
                    return Error.Validation("Cannot determine AdminId for User scope");
                break;

            case MenuOverrideScope.Tenant:
                tenantId = request.TenantId ?? _currentUser.TenantId;
                if (!tenantId.HasValue)
                {
                    // Super admin (no tenant) — fall back to personal override
                    adminId = _currentUser.Id;
                    if (!adminId.HasValue)
                        return Error.Validation("Cannot determine AdminId for fallback User scope");
                    effectiveScope = MenuOverrideScope.User;
                }
                break;

            case MenuOverrideScope.TenantAndChildren:
                tenantId = request.TenantId ?? _currentUser.TenantId;
                if (!tenantId.HasValue)
                {
                    // Super admin (no tenant) — global override (both IDs null = applies to all)
                    // adminId and tenantId remain null → this is a system-wide override
                }
                break;
        }

        // 4. Try to find existing override (upsert)
        var existing = await _overrideRepository.FindByKeyAsync(
            request.MenuItemId,
            tenantId,
            adminId,
            ct
        );

        if (existing != null)
        {
            // Update existing override
            existing.Scope = effectiveScope;
            existing.NameEnOverride = request.NameEnOverride;
            existing.NameArOverride = request.NameArOverride;
            existing.OrderOverride = request.OrderOverride;
            existing.ParentMenuItemIdOverride = request.ParentMenuItemIdOverride;
            existing.IsHidden = request.IsHidden;
            existing.ModifiedAt = DateTime.UtcNow;

            _overrideRepository.Update(existing);
            await _unitOfWork.SaveChangesAsync(ct);
            return existing.Id;
        }

        // 5. Create new override
        var newOverride = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = request.MenuItemId,
            TenantId = tenantId,
            AdminId = adminId,
            Scope = effectiveScope,
            NameEnOverride = request.NameEnOverride,
            NameArOverride = request.NameArOverride,
            OrderOverride = request.OrderOverride,
            ParentMenuItemIdOverride = request.ParentMenuItemIdOverride,
            IsHidden = request.IsHidden,
            CreatedAt = DateTime.UtcNow,
        };

        await _overrideRepository.AddAsync(newOverride, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        return newOverride.Id;
    }
}
