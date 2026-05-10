using Identity.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using AstraFlow.Mediator;
using Core.Application.Cqrs;
using Core.Domain.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

public sealed class CreateMenuItemCommandHandler : ICommandHandler<CreateMenuItemCommand, Guid>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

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
