namespace Core.Application.Documents;

/// <summary>
/// Controls platform vs. tenant visual branding in rendered documents and reports.
/// </summary>
public enum DocumentBrandingMode
{
    ScripeDefault = 1,
    CoBranded = 2,
    TenantWhiteLabel = 3,
}
