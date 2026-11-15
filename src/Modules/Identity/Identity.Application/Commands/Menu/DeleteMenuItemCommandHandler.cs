using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteMenuItemCommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteMenuItemCommandHandler : IRequestHandler<DeleteMenuItemCommand, Result>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteMenuItemCommandHandler"/> class.
    /// </summary>
    public DeleteMenuItemCommandHandler(
        IMenuItemRepository menuItemRepository,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _menuItemRepository = menuItemRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    /// <summary>
    /// Handles the delete menu item operation.
    /// </summary>
    public async Task<Result> Handle(DeleteMenuItemCommand request, CancellationToken ct)
    {
        var menuItem = await _menuItemRepository.GetByIdAsync(request.Id, ct);
        if (menuItem == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("menuItem"));
        }

        _menuItemRepository.Delete(menuItem);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
