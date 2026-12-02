using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Executes the business operations for processing the <see cref="CreateMenuItemCommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class CreateMenuItemCommandHandler
    : IRequestHandler<CreateMenuItemCommand, Result<Guid>>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of the <see cref="CreateMenuItemCommandHandler"/> class.
    /// </summary>
    public CreateMenuItemCommandHandler(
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
    /// Handles the create menu item operation.
    /// </summary>
    public async Task<Result<Guid>> Handle(CreateMenuItemCommand request, CancellationToken ct)
    {
        // Check slug uniqueness
        if (await _menuItemRepository.SlugExistsAsync(request.Slug, null, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["menu.slugAlreadyExists", new { slug = request.Slug }]
            );
        }

        var menuItem = new MenuItem
        {
            Id = Guid.NewGuid(),
            Slug = request.Slug,
            NameEn = request.NameEn,
            NameAr = request.NameAr,
            Href = request.Href,
            Icon = request.Icon,
            Order = request.Order,
            ParentMenuItemId = request.ParentMenuItemId,
            Resource = request.Resource,
            TenantScopeJson = request.TenantScopeJson,
            FeatureFlag = request.FeatureFlag,
            WorkspaceId = request.WorkspaceId,
            RequiresTenantContext = request.RequiresTenantContext,
            IsActive = true,
            IsSystem = false, // Admin-created items are not system items
            CreatedAt = DateTime.UtcNow,
        };

        await _menuItemRepository.AddAsync(menuItem, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return menuItem.Id;
    }
}
