using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Executes the business operations for processing the <see cref="ReorderMenuItemsCommand"/>.
/// Integrates with atomic database tracking changes, and localized response codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class ReorderMenuItemsCommandHandler
    : IRequestHandler<ReorderMenuItemsCommand, Result>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="ReorderMenuItemsCommandHandler"/>.
    /// </summary>
    public ReorderMenuItemsCommandHandler(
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
    /// Updates display order and hierarchy parent references across multiple menu items.
    /// </summary>
    public async Task<Result> Handle(ReorderMenuItemsCommand request, CancellationToken ct)
    {
        foreach (var item in request.Items)
        {
            var menuItem = await _menuItemRepository.GetByIdAsync(item.Id, ct);
            if (menuItem == null)
            {
                return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("menuItem"));
            }

            menuItem.Order = item.Order;
            menuItem.ParentMenuItemId = item.ParentMenuItemId;
            menuItem.ModifiedAt = DateTime.UtcNow;

            _menuItemRepository.Update(menuItem);
            menuItem.AdvanceRowVersion();
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (Exception ex) when (ex.GetType().Name == "DbUpdateConcurrencyException")
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "One or more menu items were modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }
}
