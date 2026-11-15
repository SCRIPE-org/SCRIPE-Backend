namespace Identity.Application.Queries.Menu;

/// <summary>
/// Canonical string constants for <see cref="AuthorizedRouteDescriptor.AccessState"/>.
/// </summary>
public static class MenuAccessState
{
    public const string Authorized = "authorized";
    public const string TenantContextRequired = "tenant_context_required";
    public const string PlatformContextRequired = "platform_context_required";
    public const string FeatureDisabled = "feature_disabled";
}
