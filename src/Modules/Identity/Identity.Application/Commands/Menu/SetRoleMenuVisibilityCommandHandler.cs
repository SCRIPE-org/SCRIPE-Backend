using Core.Application.Common;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

public sealed class SetRoleMenuVisibilityCommandHandler
    : ICommandHandler<SetRoleMenuVisibilityCommand>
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
