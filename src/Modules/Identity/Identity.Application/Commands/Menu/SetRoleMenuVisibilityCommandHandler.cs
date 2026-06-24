using Core.Application.Common;
using AstraFlow.Mediator;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Executes the business operations for processing the <see cref="SetRoleMenuVisibility"/> command.
/// Coordinates mutations and saves modifications into repository storage.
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
