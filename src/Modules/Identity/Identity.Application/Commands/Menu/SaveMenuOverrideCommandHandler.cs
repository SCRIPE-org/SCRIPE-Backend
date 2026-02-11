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
        Guid? adminId = null;
        Guid? tenantId = null;

        switch (request.Scope)
        {
            case MenuOverrideScope.User:
                adminId = request.AdminId ?? _currentUser.Id;
                if (!adminId.HasValue)
                    return Error.Validation("Cannot determine AdminId for User scope");
                break;
            case MenuOverrideScope.Tenant:
            case MenuOverrideScope.TenantAndChildren:
                tenantId = request.TenantId ?? _currentUser.TenantId;
                if (!tenantId.HasValue)
                    return Error.Validation(
                        "Cannot determine TenantId for Tenant/TenantAndChildren scope"
                    );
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
            existing.Scope = request.Scope;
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
            Scope = request.Scope,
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
