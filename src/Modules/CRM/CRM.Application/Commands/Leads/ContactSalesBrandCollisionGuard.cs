using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Core.Domain.ReferenceData;
using Microsoft.Extensions.Logging;

namespace CRM.Application.Commands.Leads;

/// <summary>
/// Evaluates public contact-sales company claims against existing customer workspaces,
/// internal company tenants (<c>SCRIPE</c>), and reserved internal brand identifiers.
/// </summary>
internal static partial class ContactSalesBrandCollisionGuard
{
    private static readonly HashSet<string> ReservedInternalBrandSlugs = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        InternalTenantConstants.ScripeTenantCode,
        InternalTenantConstants.ScripeTenantName,
        "SCRIPEAPP",
        "SCRIPE-APP",
        "SCRIPE-HQ",
        "SCRIPE-ADMIN-SCRIPE-ORG",
        "SCRIPE-ORG",
        "INTERNAL",
        "PLATFORM",
    };

    private static readonly HashSet<string> ReservedInternalBrandDomains = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        InternalTenantConstants.ScripePrimarySubdomain,
        "scripe.org",
    };

    /// <summary>
    /// Validates whether the submitted company name collides with an existing workspace,
    /// an internal tenant identity, or a reserved internal brand identifier.
    /// </summary>
    /// <param name="company">Raw submitted company name.</param>
    /// <param name="tenantInfoResolver">Cross-module tenant resolver.</param>
    /// <param name="localizer">Localizer for conflict error messages.</param>
    /// <param name="logger">Logger for security and diagnostic traces.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A conflict <see cref="Error"/> if a collision is detected; otherwise <c>null</c>.</returns>
    public static async Task<Error?> CheckCollisionAsync(
        string company,
        ITenantInfoResolver tenantInfoResolver,
        ILocalizer localizer,
        ILogger logger,
        CancellationToken ct
    )
    {
        var normalizedCompany = NormalizeComparisonText(company);
        var subdomainCode = NormalizeSubdomain(company);

        if (
            ReservedInternalBrandDomains.Contains(normalizedCompany)
            || (
                !string.IsNullOrEmpty(subdomainCode)
                && ReservedInternalBrandSlugs.Contains(subdomainCode)
            )
        )
        {
            logger.LogWarning(
                "Contact-sales tenant check blocked reserved internal brand submission"
            );
            return Error.Conflict("workspace_exists", localizer["error.workspaceExists"]);
        }

        if (!string.IsNullOrEmpty(subdomainCode))
        {
            var tenantByCode = await tenantInfoResolver.GetByCodeAsync(subdomainCode, ct);
            if (tenantByCode != null)
            {
                logger.LogInformation(
                    "Contact-sales tenant check matched existing workspace {TenantId}",
                    tenantByCode.Id
                );
                return Error.Conflict("workspace_exists", localizer["error.workspaceExists"]);
            }
        }

        var tenantsByName = await tenantInfoResolver.SearchAsync(
            normalizedCompany,
            maxResults: 10,
            ct
        );
        var tenantByName = tenantsByName.FirstOrDefault(t =>
            string.Equals(
                NormalizeComparisonText(t.Name),
                normalizedCompany,
                StringComparison.OrdinalIgnoreCase
            )
            || (
                !string.IsNullOrWhiteSpace(t.CompanyName)
                && string.Equals(
                    NormalizeComparisonText(t.CompanyName),
                    normalizedCompany,
                    StringComparison.OrdinalIgnoreCase
                )
            )
        );
        if (tenantByName != null)
        {
            logger.LogInformation(
                "Contact-sales tenant check matched workspace {TenantId}",
                tenantByName.Id
            );
            return Error.Conflict("workspace_exists", localizer["error.workspaceExists"]);
        }

        var internalIds = await tenantInfoResolver.GetInternalTenantIdsAsync(ct);
        if (internalIds is { Count: > 0 })
        {
            var internalTenants = await tenantInfoResolver.GetByIdsAsync(internalIds, ct);
            foreach (var internalTenant in internalTenants.Values)
            {
                if (MatchesTenantIdentity(internalTenant, normalizedCompany, subdomainCode))
                {
                    logger.LogWarning(
                        "Contact-sales tenant check matched internal workspace {TenantId}",
                        internalTenant.Id
                    );
                    return Error.Conflict("workspace_exists", localizer["error.workspaceExists"]);
                }
            }
        }

        return null;
    }

    private static bool MatchesTenantIdentity(
        TenantBasicInfo tenant,
        string normalizedCompany,
        string subdomainCode
    )
    {
        if (
            !string.IsNullOrEmpty(subdomainCode)
            && string.Equals(
                NormalizeSubdomain(tenant.Code),
                subdomainCode,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return true;
        }

        if (
            string.Equals(
                NormalizeComparisonText(tenant.Name),
                normalizedCompany,
                StringComparison.OrdinalIgnoreCase
            )
            || (
                !string.IsNullOrEmpty(subdomainCode)
                && string.Equals(
                    NormalizeSubdomain(tenant.Name),
                    subdomainCode,
                    StringComparison.OrdinalIgnoreCase
                )
            )
        )
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(tenant.CompanyName)
            && (
                string.Equals(
                    NormalizeComparisonText(tenant.CompanyName),
                    normalizedCompany,
                    StringComparison.OrdinalIgnoreCase
                )
                || (
                    !string.IsNullOrEmpty(subdomainCode)
                    && string.Equals(
                        NormalizeSubdomain(tenant.CompanyName),
                        subdomainCode,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
            );
    }

    /// <summary>
    /// Normalizes company or tenant display text using Unicode NFKC compatibility decomposition,
    /// stripping invisible format characters and collapsing whitespace for collision comparisons.
    /// </summary>
    /// <param name="value">Raw company or tenant display string.</param>
    /// <returns>Normalized comparison string, or <see cref="string.Empty"/> when blank.</returns>
    internal static string NormalizeComparisonText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var nfkc = value.Normalize(NormalizationForm.FormKC);
        var builder = new StringBuilder(nfkc.Length);
        foreach (var ch in nfkc)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.Format)
            {
                continue;
            }

            builder.Append(ch);
        }

        return WhitespaceRegex().Replace(builder.ToString(), " ").Trim();
    }

    /// <summary>
    /// Derives a normalized uppercase subdomain/code slug from a company or tenant name
    /// after compatibility normalization.
    /// </summary>
    /// <param name="companyName">Raw company or tenant name.</param>
    /// <returns>Normalized uppercase alphanumeric/hyphen slug capped at 63 characters.</returns>
    internal static string NormalizeSubdomain(string? companyName)
    {
        if (string.IsNullOrWhiteSpace(companyName))
        {
            return string.Empty;
        }

        var text = NormalizeComparisonText(companyName).ToLowerInvariant();
        text = WhitespaceRegex().Replace(text, "-");
        text = NonSubdomainCharRegex().Replace(text, string.Empty);
        text = ConsecutiveHyphenRegex().Replace(text, "-");
        text = text.Trim('-');

        if (text.Length > 63)
        {
            text = text[..63];
        }

        return text.ToUpperInvariant();
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhitespaceRegex();

    [GeneratedRegex(@"[^a-z0-9-]")]
    private static partial Regex NonSubdomainCharRegex();

    [GeneratedRegex(@"-+")]
    private static partial Regex ConsecutiveHyphenRegex();
}
