using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Messaging;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

public sealed class DeleteMenuOverrideCommandHandler : ICommandHandler<DeleteMenuOverrideCommand>
{
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteMenuOverrideCommandHandler(
        ITenantMenuOverrideRepository overrideRepository,
        ICurrentUser currentUser,
        IUnitOfWork unitOfWork
    )
    {
        _overrideRepository = overrideRepository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeleteMenuOverrideCommand request, CancellationToken ct)
    {
        var existing = await _overrideRepository.GetByIdAsync(request.Id, ct);
        if (existing == null)
            return Error.NotFound("TenantMenuOverride", request.Id);

        // Per-scope permission + ownership check (super admins bypass)
        if (!_currentUser.IsSuperAdmin)
        {
            var requiredPermission = existing.Scope switch
            {
                MenuOverrideScope.User => "menus.customize",
                MenuOverrideScope.Tenant => "menus.customize_tenant",
                MenuOverrideScope.TenantAndChildren => "menus.customize_global",
                _ => "menus.customize",
            };

            if (!_currentUser.HasPermission(requiredPermission))
                return Error.Forbidden(
                    $"Permission '{requiredPermission}' is required to delete {existing.Scope} scope overrides"
                );

            // Ownership check: User-scope overrides can only be deleted by the admin who created them
            if (existing.Scope == MenuOverrideScope.User && existing.AdminId != _currentUser.Id)
                return Error.Forbidden("You can only delete your own user-scope overrides");

            // Tenant/T&C overrides: must belong to the admin's own tenant
            if (
                existing.Scope is MenuOverrideScope.Tenant or MenuOverrideScope.TenantAndChildren
                && existing.TenantId != _currentUser.TenantId
            )
                return Error.Forbidden("You can only delete overrides for your own tenant");
        }

        _overrideRepository.Delete(existing);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
