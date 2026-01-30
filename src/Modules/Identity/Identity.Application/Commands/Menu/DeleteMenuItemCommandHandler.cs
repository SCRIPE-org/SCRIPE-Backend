using Core.Application.Common;
using Core.Application.Messaging;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

public sealed class DeleteMenuItemCommandHandler : ICommandHandler<DeleteMenuItemCommand>
{
    private readonly IMenuItemRepository _menuItemRepository;

    public DeleteMenuItemCommandHandler(IMenuItemRepository menuItemRepository)
    {
        _menuItemRepository = menuItemRepository;
    }

    public async Task<Result> Handle(DeleteMenuItemCommand request, CancellationToken ct)
    {
        var menuItem = await _menuItemRepository.GetByIdAsync(request.Id, ct);
        if (menuItem == null)
        {
            return Error.NotFound("MenuItem", request.Id);
        }

        _menuItemRepository.Delete(menuItem);

        return Result.Success();
    }
}
