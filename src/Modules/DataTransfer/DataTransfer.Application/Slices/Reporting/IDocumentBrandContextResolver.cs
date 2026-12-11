using Core.Application.Documents;

namespace DataTransfer.Application.Abstractions;

/// <summary>
/// Resolves tenant-aware <see cref="DocumentBrandContext"/> instances from tenant info,
/// commercial feature flags (<c>Tenancy.Logo.Enabled</c>, <c>Tenancy.Branding.Enabled</c>),
/// and internal blob/file storage with WCAG 2.1 contrast enforcement.
/// </summary>
public interface IDocumentBrandContextResolver
{
    /// <summary>
    /// Resolves branding, verified logo bytes, and accessible Nexus/tenant color tokens for a tenant.
    /// </summary>
    Task<DocumentBrandContext> ResolveAsync(
        Guid tenantId,
        string? locale = "en",
        bool preferTenantBranding = true,
        CancellationToken ct = default
    );
}
