namespace Entitlements.Application.Abstractions;

/// <summary>
/// Opt-in marker for Entitlements Platform Admin commands and queries that legitimately read or
/// mutate tenant-owned (<c>StrictTenant</c>) or platform-only records under an explicit
/// <c>PlatformOnly</c> permission.
/// </summary>
public interface IPlatformEntitlementsRlsRequest
{
    /// <summary>
    /// Gets the exact <c>PlatformOnly</c> permission code required to activate
    /// <see cref="Core.Domain.RowLevelSecurity.RlsElevationReason.PlatformCrossTenant"/>
    /// for this request.
    /// </summary>
    string RequiredPlatformPermission { get; }

    /// <summary>
    /// Gets a value indicating whether a verified Platform Admin (<c>ClaimTenantId == null</c>,
    /// non-membership) may also activate elevation while drilled into a tenant context
    /// (for example, explicit target-tenant subscription or override operations).
    /// Defaults to <see langword="false"/> for platform-wide listings and aggregates.
    /// </summary>
    bool AllowDuringDrillDown => false;
}
