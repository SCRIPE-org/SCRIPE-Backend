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

        // Retire ALL active legacy tenant-less personal overrides when re-saving in an explicit tenant
        // context, validating first that deleting all matching legacy rows cannot expose a cycle.
        IReadOnlyList<TenantMenuOverride> legacyPersonalToRetire = [];
        if (request.Scope == MenuOverrideScope.User && tenantId.HasValue && adminId.HasValue)
        {
            using var rlsScope = _rlsElevation?.Begin(
                RlsElevationReason.PlatformCrossTenant,
                "SaveMenuOverrideCommandHandler.LookupAndValidateLegacyPersonalOverride"
            );
            legacyPersonalToRetire =
                await _overrideRepository.GetActiveLegacyUnscopedUserOverridesByKeyAsync(
                    request.MenuItemId,
                    adminId.Value,
                    ct
                );
            if (legacyPersonalToRetire.Count > 0)
            {
                var additionalIds = legacyPersonalToRetire.Skip(1).Select(o => o.Id).ToHashSet();
                if (
                    await MenuOverrideResolutionHelper.WouldCreateParentCycleOnDeleteAsync(
                        _menuItemRepository,
                        _overrideRepository,
                        legacyPersonalToRetire[0],
                        ct,
                        additionalIds
                    )
                )
                {
                    return Error.Validation(
                        ErrorCodes.ValidationFailed,
                        "Retiring the legacy personal menu override would expose a circular parent hierarchy."
                    );
                }
            }
        }

        var orderOverride = request.OrderOverride;
        var matchingRows = await _overrideRepository.FindAllByKeyAsync(
            request.MenuItemId,
            tenantId,
            adminId,
            ct
        );
        var existing = matchingRows.FirstOrDefault();
        var activeDuplicates = matchingRows.Skip(1).Where(o => !o.IsDeleted).ToList();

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
            RetireOverrides(activeDuplicates);
            RetireOverrides(legacyPersonalToRetire);

            await SaveOverrideWithOptionalLegacyElevationAsync(
                legacyPersonalToRetire.Count > 0,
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
        RetireOverrides(activeDuplicates);
        RetireOverrides(legacyPersonalToRetire);

        await SaveOverrideWithOptionalLegacyElevationAsync(legacyPersonalToRetire.Count > 0, ct);
        return newOverride.Id;
    }

    private void RetireOverrides(IEnumerable<TenantMenuOverride> overridesToRetire)
    {
        foreach (var row in overridesToRetire)
        {
            _overrideRepository.Delete(row);
        }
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
