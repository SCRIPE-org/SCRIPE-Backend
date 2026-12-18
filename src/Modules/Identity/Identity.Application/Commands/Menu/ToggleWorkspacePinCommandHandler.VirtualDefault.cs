using Identity.Application.DTOs.Menu;
using Identity.Application.Queries.Menu;
using Identity.Domain.Entities;
using WorkspaceEntity = Identity.Domain.Entities.Workspace;

namespace Identity.Application.Commands.Menu;

/// <summary>
/// Reconciles first-toggle persistence against virtual default workspace selection.
/// </summary>
public sealed partial class ToggleWorkspacePinCommandHandler
{
    private async Task<TogglePinResponse> ReconcileVirtualDefaultToggleAsync(
        Guid adminId,
        Guid? tenantContext,
        WorkspaceEntity requestedWorkspace,
        WorkspaceEntity virtualDefault,
        CancellationToken ct
    )
    {
        var unpinningDefault = virtualDefault.Id == requestedWorkspace.Id;
        var pendingAdds = new List<AdminWorkspacePin>(2);
        try
        {
            if (unpinningDefault)
            {
                var unpinnedMarker = AdminWorkspacePin.CreateUnpinned(
                    adminId,
                    tenantContext,
                    requestedWorkspace.Id,
                    adminId
                );
                pendingAdds.Add(unpinnedMarker);
                await _pinRepository.AddAsync(unpinnedMarker, ct);
                await _unitOfWork.SaveChangesAsync(ct);
                if (_navCacheStampService is not null)
                    await _navCacheStampService.BumpUserAsync(adminId, ct);
                return new TogglePinResponse(IsPinned: false, PinSortOrder: null);
            }

            // Pinning a sibling workspace before any pin row existed materializes the
            // virtual default first so it remains pinned alongside the newly pinned sibling.
            var defaultPin = AdminWorkspacePin.Create(
                adminId,
                tenantContext,
                virtualDefault.Id,
                sortOrder: 0
            );
            var siblingPin = AdminWorkspacePin.Create(
                adminId,
                tenantContext,
                requestedWorkspace.Id,
                sortOrder: 10
            );
            pendingAdds.Add(defaultPin);
            pendingAdds.Add(siblingPin);
            await _pinRepository.AddAsync(defaultPin, ct);
            await _pinRepository.AddAsync(siblingPin, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            if (_navCacheStampService is not null)
                await _navCacheStampService.BumpUserAsync(adminId, ct);
            return new TogglePinResponse(IsPinned: true, PinSortOrder: 10);
        }
        catch (Exception ex) when (DefaultPinnedWorkspaceSelector.IsDuplicateKeyException(ex))
        {
            // Detach uncommitted Added entries from the failed batch before retrying or reading.
            foreach (var failedAdd in pendingAdds)
                _pinRepository.Remove(failedAdd);

            var existingAfterRace = await _pinRepository.GetIncludingDeletedAsync(
                adminId,
                tenantContext,
                requestedWorkspace.Id,
                ct
            );

            if (unpinningDefault)
            {
                if (existingAfterRace is { IsDeleted: false })
                {
                    _pinRepository.Remove(existingAfterRace);
                    await _unitOfWork.SaveChangesAsync(ct);
                    if (_navCacheStampService is not null)
                        await _navCacheStampService.BumpUserAsync(adminId, ct);
                }
                else if (existingAfterRace is null)
                {
                    var retryMarker = AdminWorkspacePin.CreateUnpinned(
                        adminId,
                        tenantContext,
                        requestedWorkspace.Id,
                        adminId
                    );
                    await _pinRepository.AddAsync(retryMarker, ct);
                    await _unitOfWork.SaveChangesAsync(ct);
                    if (_navCacheStampService is not null)
                        await _navCacheStampService.BumpUserAsync(adminId, ct);
                }

                return new TogglePinResponse(IsPinned: false, PinSortOrder: null);
            }

            if (existingAfterRace is { IsDeleted: false })
            {
                return new TogglePinResponse(
                    IsPinned: true,
                    PinSortOrder: existingAfterRace.SortOrder
                );
            }

            var retrySortOrder = await _pinRepository.GetNextSortOrderAsync(
                adminId,
                tenantContext,
                ct
            );
            try
            {
                if (existingAfterRace is { IsDeleted: true })
                {
                    existingAfterRace.Reactivate(retrySortOrder);
                }
                else
                {
                    var retryPin = AdminWorkspacePin.Create(
                        adminId,
                        tenantContext,
                        requestedWorkspace.Id,
                        retrySortOrder
                    );
                    await _pinRepository.AddAsync(retryPin, ct);
                }

                await _unitOfWork.SaveChangesAsync(ct);
                if (_navCacheStampService is not null)
                    await _navCacheStampService.BumpUserAsync(adminId, ct);
                return new TogglePinResponse(IsPinned: true, PinSortOrder: retrySortOrder);
            }
            catch (Exception retryEx)
                when (DefaultPinnedWorkspaceSelector.IsDuplicateKeyException(retryEx))
            {
                var racedSibling = await _pinRepository.GetAsync(
                    adminId,
                    tenantContext,
                    requestedWorkspace.Id,
                    ct
                );
                return racedSibling is not null
                    ? new TogglePinResponse(IsPinned: true, PinSortOrder: racedSibling.SortOrder)
                    : new TogglePinResponse(IsPinned: false, PinSortOrder: null);
            }
        }
    }

    private string ResolveText(string key, string fallback)
    {
        if (_l is null)
            return fallback;

        var localized = _l[key];
        return
            string.IsNullOrWhiteSpace(localized)
            || string.Equals(localized, key, StringComparison.Ordinal)
            ? fallback
            : localized;
    }
}
