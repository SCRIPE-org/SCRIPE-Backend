using AstraFlow.Mediator;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Executes the business operations for processing the <see cref="UpdateMenuItemCommand"/>.
/// Integrates with atomic database tracking changes, and localized response codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class UpdateMenuItemCommandHandler : IRequestHandler<UpdateMenuItemCommand, Result>
{
    private readonly IMenuItemRepository _menuItemRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;

    /// <summary>
    /// Initializes a new instance of <see cref="UpdateMenuItemCommandHandler"/>.
    /// </summary>
    public UpdateMenuItemCommandHandler(
        IMenuItemRepository menuItemRepository,
        IRoleRepository roleRepository,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer
    )
    {
        _menuItemRepository = menuItemRepository;
        _roleRepository = roleRepository;
        _unitOfWork = unitOfWork;
        _l = localizer;
    }

    /// <summary>
    /// Updates metadata and routing configuration for an existing navigation menu item.
    /// </summary>
    public async Task<Result> Handle(UpdateMenuItemCommand request, CancellationToken ct)
    {
        var menuItem = await _menuItemRepository.GetByIdAsync(request.Id, ct);
        if (menuItem == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("menuItem"));
        }

        if (
            request.RowVersion is { Length: > 0 }
            && menuItem.RowVersion is { Length: > 0 }
            && !menuItem.RowVersion.SequenceEqual(request.RowVersion)
        )
        {
            var conflictMsg = _l["entity.concurrencyConflict"];
            return Error.Conflict(
                ErrorCodes.ConcurrencyConflict,
                string.IsNullOrWhiteSpace(conflictMsg)
                || conflictMsg == "entity.concurrencyConflict"
                    ? "The menu item record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        var normalizedSlug = request.Slug.Trim().ToLowerInvariant();
        var existingNormalizedSlug = menuItem.Slug.Trim().ToLowerInvariant();
        var slugChanged = !string.Equals(
            existingNormalizedSlug,
            normalizedSlug,
            StringComparison.Ordinal
        );
        if (slugChanged && menuItem.IsSystem)
        {
            var immutableMsg = _l["menu.systemSlugImmutable"];
            return Error.Validation(
                ErrorCodes.MenuSystemSlugImmutable,
                string.IsNullOrWhiteSpace(immutableMsg)
                || immutableMsg == "menu.systemSlugImmutable"
                    ? "The slug of a built-in system menu item cannot be modified."
                    : immutableMsg
            );
        }

        if (
            !menuItem.IsSystem
            && slugChanged
            && !LandingTargetParser.IsSyntaxValid($"menu:{normalizedSlug}")
        )
        {
            var invalidSlugMsg = _l["menu.invalidSlugFormat"];
            return Error.Validation(
                ErrorCodes.InvalidLandingTarget,
                string.IsNullOrWhiteSpace(invalidSlugMsg)
                || invalidSlugMsg == "menu.invalidSlugFormat"
                    ? "Custom menu item slug must contain 1 to 100 lowercase ASCII letters, digits, hyphens, or underscores."
                    : invalidSlugMsg
            );
        }

        // Check slug uniqueness (excluding current)
        var targetSlugForLookup = menuItem.IsSystem ? menuItem.Slug : normalizedSlug;
        if (await _menuItemRepository.SlugExistsAsync(targetSlugForLookup, request.Id, ct))
        {
            return Error.Conflict(
                ErrorCodes.AlreadyExists,
                _l["menu.slugAlreadyExists", new { slug = targetSlugForLookup }]
            );
        }

        if (!menuItem.IsSystem)
        {
            menuItem.Slug = normalizedSlug;
        }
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
        menuItem.AdvanceRowVersion();

        if (slugChanged)
        {
            await _roleRepository.UpdateLandingTargetByMenuSlugAsync(
                $"menu:{existingNormalizedSlug}",
                $"menu:{normalizedSlug}",
                ct
            );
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
                    ? "The menu item record was modified by another operation. Please refresh and retry."
                    : conflictMsg
            );
        }

        return Result.Success();
    }
}
