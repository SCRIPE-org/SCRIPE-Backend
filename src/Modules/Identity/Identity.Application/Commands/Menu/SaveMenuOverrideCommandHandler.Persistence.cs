using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Transactional cycle validation, legacy override retirement, and persistence partial for
/// <see cref="SaveMenuOverrideCommandHandler"/>.
/// </summary>
public sealed partial class SaveMenuOverrideCommandHandler
{
    private async Task<Result<Guid>> ValidateAndPersistOverrideAsync(
        SaveMenuOverrideCommand request,
        Guid? parentOverride,
        Guid? adminId,
        Guid? tenantId,
        CancellationToken ct
    )
    {
        if (
            await MenuOverrideResolutionHelper.WouldCreateParentCycleAsync(
                _menuItemRepository,
                _overrideRepository,
                request.MenuItemId,
                parentOverride,
                request.Scope,
                adminId,
                tenantId,
                ct
            )
        )
        {
            return Error.Validation(
                ErrorCodes.ValidationFailed,
                "Circular parent menu override hierarchy detected."
            );
        }

        // Retire any legacy tenant-less personal override when re-saving in an explicit tenant context,
        // validating first that deleting the legacy row cannot expose a cycle in the platform hierarchy.
        TenantMenuOverride? legacyPersonalToRetire = null;
        if (request.Scope == MenuOverrideScope.User && tenantId.HasValue && adminId.HasValue)
        {
            using var rlsScope = _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "SaveMenuOverrideCommandHandler.LookupAndValidateLegacyPersonalOverride"
            );
            legacyPersonalToRetire =
                await _overrideRepository.FindLegacyUnscopedUserOverrideByKeyAsync(
                    request.MenuItemId,
                    adminId.Value,
                    ct
                );
            if (
                legacyPersonalToRetire is not null
                && await MenuOverrideResolutionHelper.WouldCreateParentCycleOnDeleteAsync(
                    _menuItemRepository,
                    _overrideRepository,
                    legacyPersonalToRetire,
                    ct
                )
            )
            {
                return Error.Validation(
                    ErrorCodes.ValidationFailed,
                    "Retiring the legacy personal menu override would expose a circular parent hierarchy."
                );
            }
        }

        var orderOverride = request.OrderOverride;
        var existing = await _overrideRepository.FindByKeyAsync(
            request.MenuItemId,
            tenantId,
            adminId,
            ct
        );

        if (existing != null)
        {
            // Update existing override (or resurrect if soft-deleted)
            existing.IsDeleted = false;
            existing.DeletedAt = null;
            existing.DeletedBy = null;
            existing.Scope = request.Scope;
            existing.NameEnOverride = request.NameEnOverride;
            existing.NameArOverride = request.NameArOverride;
            existing.OrderOverride = orderOverride;
            existing.ParentMenuItemIdOverride = parentOverride;
            existing.IsHidden = request.IsHidden;
            existing.TenantId = tenantId;
            existing.ModifiedAt = DateTime.UtcNow;
            existing.AdvanceRowVersion();

            _overrideRepository.Update(existing);
            if (legacyPersonalToRetire is not null)
            {
                _overrideRepository.Delete(legacyPersonalToRetire);
            }

            await SaveOverrideWithOptionalLegacyElevationAsync(
                legacyPersonalToRetire is not null,
                ct
            );
            return existing.Id;
        }

        var newOverride = new TenantMenuOverride
        {
            Id = Guid.NewGuid(),
            MenuItemId = request.MenuItemId,
            TenantId = tenantId,
            AdminId = adminId,
            Scope = request.Scope,
            NameEnOverride = request.NameEnOverride,
            NameArOverride = request.NameArOverride,
            OrderOverride = orderOverride,
            ParentMenuItemIdOverride = parentOverride,
            IsHidden = request.IsHidden,
            CreatedAt = DateTime.UtcNow,
        };

        await _overrideRepository.AddAsync(newOverride, ct);
        if (legacyPersonalToRetire is not null)
        {
            _overrideRepository.Delete(legacyPersonalToRetire);
        }

        await SaveOverrideWithOptionalLegacyElevationAsync(legacyPersonalToRetire is not null, ct);
        return newOverride.Id;
    }

    private async Task SaveOverrideWithOptionalLegacyElevationAsync(
        bool requiresLegacyRetirementElevation,
        CancellationToken ct
    )
    {
        using var rlsScope = requiresLegacyRetirementElevation
            ? _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "SaveMenuOverrideCommandHandler.RetireLegacyPersonalOverride"
            )
            : null;
        await _unitOfWork.SaveChangesAsync(ct);
    }
}
