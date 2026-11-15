namespace Identity.Application.DTOs.Tenant;

/// <summary>
/// Wrapper for GET /domains response — includes config metadata for the UI.
/// </summary>
public sealed record TenantDomainsListResponse(
    IReadOnlyList<TenantDomainResponse> Domains,
    string CnameTarget,
    string VerificationPrefix
);
