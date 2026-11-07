namespace Core.Application.Constants;

/// <summary>
/// Server-owned request item keys populated by security middleware.
/// </summary>
public static class TenantContextRequestItemKeys
{
    /// <summary>
    /// Tenant ID validated by tenant-context middleware after permission and grant/hierarchy checks.
    /// </summary>
    public const string ValidatedTenantId = "Scripe.ValidatedTenantContextTenantId";
}
