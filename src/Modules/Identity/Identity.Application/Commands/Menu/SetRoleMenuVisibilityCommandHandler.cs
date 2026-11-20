using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Executes the business operations for processing the <see cref="SetRoleMenuVisibilityCommand"/>.
/// Coordinates mutations and saves modifications into repository storage.
/// </summary>
public sealed class SetRoleMenuVisibilityCommandHandler
    : IRequestHandler<SetRoleMenuVisibilityCommand, Result>
{
    private readonly IRoleMenuItemRepository _roleMenuItemRepository;
    private readonly IRoleRepository? _roleRepository;
    private readonly ICurrentUser? _currentUser;
    private readonly IDataScopeService? _dataScopeService;
    private readonly ILocalizer? _l;

    /// <summary>
    /// Initializes a new instance of <see cref="SetRoleMenuVisibilityCommandHandler"/>.
    /// </summary>
    public SetRoleMenuVisibilityCommandHandler(
        IRoleMenuItemRepository roleMenuItemRepository,
        IRoleRepository? roleRepository = null,
        ICurrentUser? currentUser = null,
        IDataScopeService? dataScopeService = null,
        ILocalizer? localizer = null
    )
    {
        _roleMenuItemRepository = roleMenuItemRepository;
        _roleRepository = roleRepository;
        _currentUser = currentUser;
        _dataScopeService = dataScopeService;
        _l = localizer;
    }

    /// <summary>
    /// Sets whether a menu item is visible for the specified role.
    /// </summary>
    public async Task<Result> Handle(SetRoleMenuVisibilityCommand request, CancellationToken ct)
    {
        if (_roleRepository != null)
        {
            var role =
                await _roleRepository.GetByIdAsync(request.RoleId, ct)
                ?? await _roleRepository.GetByIdIgnoringFiltersAsync(request.RoleId, ct);
            if (role == null)
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l?.NotFound("role") ?? "Role not found"
                );
            }

            if (
                _currentUser != null
                && !AccountScopePolicyHelper.HasPermissionForTenant(
                    _currentUser,
                    "menus.update",
                    role.TenantId
                )
                && !AccountScopePolicyHelper.HasPermissionForTenant(
                    _currentUser,
                    "roles.update",
                    role.TenantId
                )
            )
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l?.NotFound("role") ?? "Role not found"
                );
            }

            if (_dataScopeService != null)
            {
                var accessibleTenantIds = await _dataScopeService.GetAccessibleTenantIdsAsync(
                    "menus.update",
                    ct
                );
                if (
                    accessibleTenantIds != null
                    && (
                        !role.TenantId.HasValue
                        || !accessibleTenantIds.Contains(role.TenantId.Value)
                    )
                )
                {
                    return Error.NotFound(
                        ErrorCodes.NotFound,
                        _l?.NotFound("role") ?? "Role not found"
                    );
                }
            }
            else if (
                _currentUser != null
                && !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
                && (!_currentUser.TenantId.HasValue || role.TenantId != _currentUser.TenantId)
            )
            {
                return Error.NotFound(
                    ErrorCodes.NotFound,
                    _l?.NotFound("role") ?? "Role not found"
                );
            }

            if (
                role.IsSystem
                && (
                    _currentUser == null
                    || !AccountScopePolicyHelper.IsSystemProtectedAdmin(_currentUser)
                )
            )
            {
                return Error.Validation(
                    ErrorCodes.RoleSystemProtected,
                    _l?["role.cannotModifySystem"] ?? "Cannot modify system role"
                );
            }
        }

        await _roleMenuItemRepository.SetVisibilityAsync(
            request.RoleId,
            request.MenuItemId,
            request.IsVisible,
            ct
        );

        return Result.Success();
    }
}
