namespace Marketplace.Application.Commands;

/// <summary>
/// Shared ownership-verification core for the six <see cref="AppListing"/>-mutating command
/// handlers (Update/Publish/Unpublish/Feature/Delete/SetPricing).
///
/// <see cref="AppListing"/> carries no <c>TenantId</c> column of its own -- ownership only
/// exists one hop away via <c>DeveloperProfileId -&gt; DeveloperProfile.TenantId</c> -- so the
/// database's automatic tenant query filter (reflection-driven off a literal "TenantId"
/// property, see <c>BaseDbContext.ApplyTenantFilters</c>) never applies to this entity. Without
/// an explicit Application-layer check, any caller holding the generic
/// applistings.update/delete permission could mutate, reprice, publish, or delete any other
/// developer's listing (cross-developer/cross-tenant IDOR).
///
/// Unlike CustomFields/Compliance's nullable-TenantId ownership guard, there is no
/// "global/shared row" bypass for a tenant-less caller here: <c>DeveloperProfile.TenantId</c>
/// is a non-nullable <see cref="Guid"/>, so a caller with no tenant context can never
/// legitimately own any app listing -- there is no platform-level equivalent to bypass to.
/// </summary>
internal static class AppListingOwnershipGuard
{
    /// <summary>
    /// Resolves the caller's own <see cref="DeveloperProfile"/> from their authenticated tenant
    /// and verifies it matches <paramref name="listing"/>'s owning developer.
    /// </summary>
    /// <returns>
    /// The <see cref="Error"/> to fail the caller's handler with if ownership does not hold;
    /// <c>null</c> if the caller may proceed.
    /// </returns>
    public static async Task<Error?> VerifyAsync(
        AppListing listing,
        ICurrentUser currentUser,
        IDeveloperProfileRepository devRepo,
        CancellationToken ct
    )
    {
        if (!currentUser.TenantId.HasValue)
            return Error.Forbidden(
                "Forbidden",
                "A tenant context is required to manage app listings."
            );

        var callerProfile = await devRepo.GetByTenantIdAsync(currentUser.TenantId.Value, ct);
        if (callerProfile is null || callerProfile.Id != listing.DeveloperProfileId)
            return Error.Forbidden("Forbidden", "You do not own this app listing.");

        return null;
    }
}
