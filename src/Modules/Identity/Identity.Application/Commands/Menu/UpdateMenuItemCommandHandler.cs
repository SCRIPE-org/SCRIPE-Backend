using Identity.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Domain.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateMenuItem"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateMenuItemCommandHandler : IRequestHandler<UpdateMenuItemCommand, Result>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    public UpdateMenuItemCommandHandler(
        IMenuItemRepository menuItemRepository,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _menuItemRepository = menuItemRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    public async Task<Result> Handle(UpdateMenuItemCommand request, CancellationToken ct)
    {
        var menuItem = await _menuItemRepository.GetByIdAsync(request.Id, ct);
        if (menuItem == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("menuItem"));
        }

        // Check slug uniqueness (excluding current)
        if (await _menuItemRepository.SlugExistsAsync(request.Slug, request.Id, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["menu.slugAlreadyExists", new { slug = request.Slug }]
            );
        }

        menuItem.Slug = request.Slug;
        menuItem.NameEn = request.NameEn;
        menuItem.NameAr = request.NameAr;
        menuItem.Href = request.Href;
        menuItem.Icon = request.Icon;
        menuItem.Order = request.Order;
        menuItem.ParentMenuItemId = request.ParentMenuItemId;
        menuItem.Resource = request.Resource;
        menuItem.TenantScopeJson = request.TenantScopeJson;
        menuItem.FeatureFlag = request.FeatureFlag;
        menuItem.IsActive = request.IsActive;
        menuItem.WorkspaceId = request.WorkspaceId;
        menuItem.RequiresTenantContext = request.RequiresTenantContext;
        menuItem.ModifiedAt = DateTime.UtcNow;

        _menuItemRepository.Update(menuItem);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success();
    }
}
