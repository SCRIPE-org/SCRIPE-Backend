using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Handles the execution of the <see cref="SetRoleMenuVisibility"/> command.
/// </summary>
public sealed class SetRoleMenuVisibilityCommandHandler
    : IRequestHandler<SetRoleMenuVisibilityCommand, Result>
{
    private readonly IRoleMenuItemRepository _roleMenuItemRepository;

    public SetRoleMenuVisibilityCommandHandler(IRoleMenuItemRepository roleMenuItemRepository)
    {
        _roleMenuItemRepository = roleMenuItemRepository;
    }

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
