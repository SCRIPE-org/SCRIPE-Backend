using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.Abstractions;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Executes the business operations for processing the <see cref="DeleteMenuOverrideCommand"/> command.
/// Integrates with atomic database tracking changes, and localized response localization codes to validate rules, update records, and persist changes.
/// </summary>
public sealed class DeleteMenuOverrideCommandHandler
    : IRequestHandler<DeleteMenuOverrideCommand, Result>
{
    private readonly ITenantMenuOverrideRepository _overrideRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ILocalizer _l;
    private readonly INavigationCacheStampService? _navCacheStampService;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeleteMenuOverrideCommandHandler"/> class.
    /// </summary>
    public DeleteMenuOverrideCommandHandler(
        ITenantMenuOverrideRepository overrideRepository,
        ICurrentUser currentUser,
        IIdentityUnitOfWork unitOfWork,
        ILocalizer localizer,
        INavigationCacheStampService? navCacheStampService = null
    )
    {
        _overrideRepository = overrideRepository;
        _currentUser = currentUser;
        _unitOfWork = unitOfWork;
        _l = localizer;
        _navCacheStampService = navCacheStampService;
    }

    /// <summary>
    /// Handles the delete menu override operation.
    /// </summary>
    public async Task<Result> Handle(DeleteMenuOverrideCommand request, CancellationToken ct)
    {
        var existing = await _overrideRepository.GetByIdAsync(request.Id, ct);
        if (existing == null)
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("menuOverride"));

        // Impersonation cannot alter personal overrides
        if (existing.Scope == MenuOverrideScope.User && _currentUser.IsImpersonating)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["auth.impersonationWriteForbidden"]);
        }

        var callerTenantId = _currentUser.EffectiveTenantId ?? _currentUser.TenantId;

        // Enforce tenant boundary even across protected-admin drilldowns
        if (callerTenantId.HasValue && existing.TenantId != callerTenantId)
        {
            return Error.Forbidden(ErrorCodes.Forbidden, _l["menu.deleteOwnTenantOverrides"]);
        }

        // Per-scope permission + ownership check (system protected admin bypasses)
        if (!_currentUser.IsSystemProtectedAdmin)
        {
            var requiredPermission = existing.Scope switch
            {
                MenuOverrideScope.User => "menus.customize",
                MenuOverrideScope.Tenant => "menus.customize_tenant",
                _ => "menus.customize",
            };

            if (!_currentUser.HasPermission(requiredPermission))
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    _l[
                        "menu.permissionRequired",
                        new { permission = requiredPermission, scope = existing.Scope }
                    ]
                );

            // Ownership check: User-scope overrides can only be deleted by the admin who created them in the same tenant context
            if (
                existing.Scope == MenuOverrideScope.User
                && (existing.AdminId != _currentUser.Id || existing.TenantId != callerTenantId)
            )
                return Error.Forbidden(ErrorCodes.Forbidden, _l["menu.deleteOwnOverrides"]);

            // Tenant overrides: must belong to the admin's own tenant
            if (existing.Scope == MenuOverrideScope.Tenant && existing.TenantId != callerTenantId)
                return Error.Forbidden(ErrorCodes.Forbidden, _l["menu.deleteOwnTenantOverrides"]);
        }

        _overrideRepository.Delete(existing);
        await _unitOfWork.SaveChangesAsync(ct);

        if (_navCacheStampService is not null)
        {
            if (existing.Scope == MenuOverrideScope.User && existing.AdminId is Guid adminId)
                await _navCacheStampService.BumpUserAsync(adminId, ct);
            else if (
                existing.Scope == MenuOverrideScope.Tenant
                && existing.TenantId is Guid tenantId
            )
                await _navCacheStampService.BumpTenantAsync(tenantId, ct);
            else
                await _navCacheStampService.BumpGlobalAsync(ct);
        }

        return Result.Success();
    }
}
