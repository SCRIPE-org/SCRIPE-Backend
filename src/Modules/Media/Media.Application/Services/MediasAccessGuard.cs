using Core.Application.Abstractions;

namespace Media.Application.Services;

/// <summary>
/// Shared fail-closed tenant isolation guards for <see cref="Media.Domain.Entities.Medias"/>
/// and <see cref="Media.Domain.Entities.MediaFile"/> handlers.
/// </summary>
internal static class MediasAccessGuard
{
    internal static bool HasTenantListAccess(ICurrentUser? currentUser) =>
        currentUser is not null
        && (
            (currentUser.EffectiveTenantId is { } tid && tid != Guid.Empty)
            || (currentUser.IsSuperAdmin && !currentUser.IsPersonalAccessToken)
        );

    internal static bool CanAccessTenant(
        ICurrentUser? currentUser,
        Guid? entityTenantId,
        Guid? requestedTenantId = null
    )
    {
        if (currentUser is null)
            return false;

        if (requestedTenantId is { } req && req != Guid.Empty)
        {
            return entityTenantId == req && currentUser.CanAccessTenant(req);
        }

        if (currentUser.EffectiveTenantId is { } effective && effective != Guid.Empty)
        {
            return entityTenantId == effective && currentUser.CanAccessTenant(effective);
        }

        return currentUser.IsSuperAdmin
            && !currentUser.IsPersonalAccessToken
            && !entityTenantId.HasValue;
    }
}
