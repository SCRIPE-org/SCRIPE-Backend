namespace Identity.Application.Services;

/// <summary>
/// Categorizes a validated central origin for Workforce (<c>Admin</c>) vs Consumer (<c>User</c>)
/// isolation without bypassing tenant domain ownership checks.
/// </summary>
public enum CentralOriginKind
{
    /// <summary>Not an authorized central origin.</summary>
    None = 0,

    /// <summary>Central authentication origin configured via <c>Tenancy:AuthBaseUrl</c>.</summary>
    CentralAuth = 1,

    /// <summary>Platform/Workforce admin origin (<c>admin.scripe.org</c>, <c>scripe.admin.scripe.org</c>, or <c>FrontendBaseUrl</c>).</summary>
    AdminPortal = 2,

    /// <summary>Exact Development/Testing loopback origin configured via <c>DevFrontendBaseUrl</c> (or loopback fallback in Dev/Testing).</summary>
    DevLoopback = 3,
}
