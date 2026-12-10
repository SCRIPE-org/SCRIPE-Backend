namespace Core.Application.Constants;

/// <summary>
/// Server-owned request item keys and mode values populated by tenant-context security middleware.
/// </summary>
public static class TenantContextRequestItemKeys
{
    /// <summary>
    /// Tenant ID validated by tenant-context middleware after permission and grant/hierarchy/membership checks.
    /// </summary>
    public const string ValidatedTenantId = "Scripe.ValidatedTenantContextTenantId";

    /// <summary>
    /// Authorization path validated by middleware (<see cref="DrillDownMode"/> or <see cref="MembershipMode"/>).
    /// </summary>
    public const string ValidatedContextMode = "Scripe.ValidatedTenantContextMode";

    /// <summary>
    /// Scoped effective role codes resolved by middleware for membership-based tenant switching.
    /// </summary>
    public const string EffectiveRoles = "Scripe.EffectiveContextRoles";

    /// <summary>
    /// Scoped target-tenant permissions resolved by middleware for membership-based tenant switching.
    /// </summary>
    public const string EffectivePermissions = "Scripe.EffectiveContextPermissions";

    /// <summary>
    /// Scoped target-tenant permission scope overrides resolved by middleware for membership-based tenant switching.
    /// </summary>
    public const string EffectivePermissionScopes = "Scripe.EffectiveContextPermissionScopes";

    /// <summary>
    /// Scoped effective restricted fields resolved by middleware for membership-based tenant switching.
    /// </summary>
    public const string EffectiveRestrictedFields = "Scripe.EffectiveContextRestrictedFields";

    /// <summary>
    /// Scoped target-tenant per-action record scopes resolved by middleware for membership-based tenant switching.
    /// </summary>
    public const string EffectivePermissionRecordScopes =
        "Scripe.EffectiveContextPermissionRecordScopes";

    /// <summary>
    /// Scoped target-tenant indivisible BoundGrant tuples resolved by middleware for membership-based tenant switching.
    /// </summary>
    public const string EffectiveBoundGrants = "Scripe.EffectiveContextBoundGrants";

    /// <summary>Marker value for hierarchy or grant-backed <c>tenants.drill_down</c> switching.</summary>
    public const string DrillDownMode = "DrillDown";

    /// <summary>Marker value for <c>identity_context.switch</c> <c>TenantMembership</c> switching.</summary>
    public const string MembershipMode = "Membership";
}
