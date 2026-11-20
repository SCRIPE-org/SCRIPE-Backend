namespace Core.Domain.ReferenceData;

/// <summary>Canonical constants for SCRIPE's internal sovereign company tenant.</summary>
public static class InternalTenantConstants
{
    /// <summary>Deterministic unique identifier for the SCRIPE internal tenant.</summary>
    public static readonly Guid ScripeTenantId = new("10000000-0000-4000-a000-000000000001");

    /// <summary>Deterministic unique identifier for the SCRIPE internal tenant super admin.</summary>
    public static readonly Guid ScripeTenantAdminId = new("10000000-0000-4000-a000-000000000002");

    /// <summary>Unique tenant code for the SCRIPE internal workspace.</summary>
    public const string ScripeTenantCode = "SCRIPE";

    /// <summary>Display name for the SCRIPE internal workspace.</summary>
    public const string ScripeTenantName = "SCRIPE";

    /// <summary>Role code assigned to the SCRIPE internal tenant super admin.</summary>
    public const string ScripeTenantSuperAdminRoleCode = "T_SCRIPE_SA";

    /// <summary>Bootstrap username for the SCRIPE internal tenant administrator.</summary>
    public const string ScripeTenantAdminUsername = "scripeadmin";

    /// <summary>Primary operational domain bound to the SCRIPE internal tenant.</summary>
    public const string ScripePrimarySubdomain = "scripe.admin.scripe.org";

    /// <summary>Internal sovereign edition slug assigned to the SCRIPE tenant.</summary>
    public const string ScripeInternalEditionName = "scripe-internal";

    /// <summary>Default verified email for the SCRIPE internal tenant administrator.</summary>
    public const string DefaultScripeTenantAdminEmail = "seif@scripe.org";

    /// <summary>Separate email reserved exclusively for the platform root superadmin.</summary>
    public const string PlatformSuperAdminEmail = "admin-seif@scripe.org";

    /// <summary>ISO 3166-1 alpha-2 country code for the SCRIPE internal tenant.</summary>
    public const string ScripeCountryCode = "EG";

    /// <summary>IANA timezone identifier for the SCRIPE internal tenant.</summary>
    public const string ScripeTimeZone = "Africa/Cairo";

    /// <summary>ISO 4217 currency code for the SCRIPE internal tenant.</summary>
    public const string ScripeCurrencyCode = "EGP";
}
