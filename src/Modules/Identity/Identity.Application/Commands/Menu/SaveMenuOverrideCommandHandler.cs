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
                _ => "menus.customize",
            };

            if (!_currentUser.HasPermission(requiredPermission))
                return Error.Forbidden(
                    $"Permission '{requiredPermission}' is required for {request.Scope} scope"
                );
        }

        // 3. Determine identity based on scope (auto from JWT)
        Guid? adminId = null;
        Guid? tenantId = null;

        switch (request.Scope)
        {
            case MenuOverrideScope.User:
                adminId = _currentUser.Id;
                if (!adminId.HasValue)
                    return Error.Validation("Cannot determine AdminId for User scope");
                break;

            case MenuOverrideScope.Tenant:
                tenantId = _currentUser.TenantId;
                if (!tenantId.HasValue)
                    return Error.Validation(
                        "Organization scope requires a tenant. "
                            + "Super admins should edit the base menu directly."
                    );
                break;

            default:
                return Error.Validation($"Invalid scope: {request.Scope}");
        }

        // 4. Handle parent override sentinel:
        // Guid.Empty = "move to root" (clear parent) — store null in DB
        // null = "don't override parent" (keep current/base value)
        // valid Guid = reparent to that ID
        var orderOverride = request.OrderOverride;
        Guid? parentOverride = request.ParentMenuItemIdOverride;

        // Note: User scope CAN set order/parent overrides (personal DnD)
        // The scope only affects who the override applies to, not which fields.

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
            existing.ModifiedAt = DateTime.UtcNow;

            _overrideRepository.Update(existing);
            await _unitOfWork.SaveChangesAsync(ct);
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
        await _unitOfWork.SaveChangesAsync(ct);
        return newOverride.Id;
    }
}
