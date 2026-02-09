using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

public sealed class ReorderMenuItemsCommandHandler : ICommandHandler<ReorderMenuItemsCommand>
{
    private readonly IMenuItemRepository _menuItemRepository;

    public ReorderMenuItemsCommandHandler(IMenuItemRepository menuItemRepository)
    {
        _menuItemRepository = menuItemRepository;
    }

    public async Task<Result> Handle(ReorderMenuItemsCommand request, CancellationToken ct)
    {
        foreach (var item in request.Items)
        {
            var menuItem = await _menuItemRepository.GetByIdAsync(item.Id, ct);
            if (menuItem == null)
            {
                return Error.NotFound("MenuItem", item.Id);
            }

            menuItem.Order = item.Order;
            menuItem.ParentMenuItemId = item.ParentMenuItemId;
            menuItem.ModifiedAt = DateTime.UtcNow;

            _menuItemRepository.Update(menuItem);
        }

        return Result.Success();
    }
}
