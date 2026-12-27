namespace Core.Domain.ReferenceData;

/// <summary>Canonical constants for SCRIPE's internal sovereign company tenant.</summary>
public static class InternalTenantConstants
{
    /// <summary>Bootstrap username for the platform root superadmin.</summary>
    public const string PlatformSuperUsername = "superadmin";

    /// <summary>Unique tenant code for the SCRIPE internal workspace.</summary>
    public const string ScripeTenantCode = "SCRIPE";

    /// <summary>Display name for the SCRIPE internal workspace.</summary>
    public const string ScripeTenantName = "SCRIPE";

    /// <summary>Role code assigned to the SCRIPE internal tenant super user.</summary>
    public const string ScripeTenantSuperUserRoleCode = "T_SCRIPE_SA";

    /// <summary>Bootstrap username for the SCRIPE internal tenant operator.</summary>
    public const string ScripeTenantUsername = "scripe_admin";

    /// <summary>Primary operational domain bound to the SCRIPE internal tenant.</summary>
    public const string ScripePrimarySubdomain = "scripe.admin.scripe.org";

    /// <summary>Internal sovereign edition slug assigned to the SCRIPE tenant.</summary>
    public const string ScripeInternalEditionName = "scripe-internal";

    /// <summary>Default verified email for the SCRIPE internal tenant operator.</summary>
    public const string DefaultScripeTenantUserEmail = "seif@scripe.org";

    /// <summary>Separate email reserved exclusively for the platform root superadmin.</summary>
    public const string PlatformSuperUserEmail = "admin-seif@scripe.org";

    /// <summary>ISO 3166-1 alpha-2 country code for the SCRIPE internal tenant.</summary>
    public const string ScripeCountryCode = "EG";

    /// <summary>IANA timezone identifier for the SCRIPE internal tenant.</summary>
    public const string ScripeTimeZone = "Africa/Cairo";

    /// <summary>ISO 4217 currency code for the SCRIPE internal tenant.</summary>
    public const string ScripeCurrencyCode = "EGP";
}
