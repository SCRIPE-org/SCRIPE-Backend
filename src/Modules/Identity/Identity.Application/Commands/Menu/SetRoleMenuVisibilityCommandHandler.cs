using AstraFlow.Mediator;
using Core.Application.Common;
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

    /// <summary>
    /// Initializes a new instance of <see cref="SetRoleMenuVisibilityCommandHandler"/>.
    /// </summary>
    public SetRoleMenuVisibilityCommandHandler(IRoleMenuItemRepository roleMenuItemRepository)
    {
        _roleMenuItemRepository = roleMenuItemRepository;
    }

    /// <summary>
    /// Sets whether a menu item is visible for the specified role.
    /// </summary>
    public async Task<Result> Handle(SetRoleMenuVisibilityCommand request, CancellationToken ct)
    {
        await _roleMenuItemRepository.SetVisibilityAsync(
            request.RoleId,
            request.MenuItemId,
            request.IsVisible,
            ct
        );

        return Result.Success();
    }
}
