using System.Collections.Frozen;

namespace Core.Application.Abstractions;

/// <summary>
/// Canonicalizes permission codes and resource identifiers to a single lowercase <c>Permission.Resource</c>
/// without truncating multi-segment resources such as <c>crm.opportunities</c>, <c>finance.payments</c>,
/// <c>datatransfer.jobs</c>, or <c>system.security</c>.
/// </summary>
public static class PermissionResourceNormalizer
{
    private static readonly FrozenSet<string> KnownMultiSegmentResources = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "catalog-pricing.apply-contract-rate",
        "catalog-pricing.apply-discount-tax",
        "catalog-pricing.calculate-quote",
        "catalog-pricing.create-catalog-item",
        "catalog-pricing.create-price-book-version",
        "catalog-pricing.override-price",
        "catalog-pricing.publish-offering",
        "catalog-pricing.retire-offering",
        "catalog-pricing.set-price-rule",
        "catalog-pricing.snapshot-price",
        "catalog-pricing.validate-eligibility",
        "catalog-pricing.view-commercials",
        "crm.accounts",
        "crm.activities",
        "crm.communications",
        "crm.contacts",
        "crm.leads",
        "crm.opportunities",
        "crm.overview",
        "crm.pipelines",
        "crm.records",
        "crm.reports",
        "crm.roles",
        "crm.settings",
        "crm.workflow_roles",
        "datatransfer.jobs",
        "datatransfer.migrations",
        "datatransfer.presets",
        "finance.payment-allocations",
        "finance.payments",
        "finance.receipts",
        "finance.receivables",
        "finance.refunds",
        "provider.sales.fulfillment",
        "sports-core.sports",
        "system.security",
        "venue.scope",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly FrozenSet<string> KnownActions = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "approve",
        "assign",
        "assign_roles",
        "assign_group",
        "audit",
        "backfill",
        "backfill-field-group-keys",
        "backfill-values",
        "bind",
        "bulk_activate",
        "bulk_deactivate",
        "bulk_delete",
        "cancel",
        "cascade_delete",
        "change-resource",
        "check-in",
        "clone",
        "close",
        "commercial-override",
        "complete",
        "configure",
        "confirm",
        "create",
        "customize",
        "customize_tenant",
        "delete",
        "devices_manage",
        "drill_down",
        "edit",
        "execute",
        "export",
        "export_pdf",
        "followup",
        "generate",
        "impersonate",
        "import",
        "install",
        "list",
        "manage",
        "manage-keys",
        "manage_links",
        "manage_members",
        "manage_permissions",
        "manage_quotas",
        "manage_reports",
        "manage_scoped",
        "manage_settings",
        "move-date-values",
        "no-show",
        "override",
        "process",
        "publish",
        "qualify",
        "read",
        "reconcile-values",
        "record",
        "remove",
        "reopen",
        "reorder",
        "repair-twins",
        "request",
        "reschedule",
        "reset_password",
        "resolve",
        "restore",
        "review",
        "scope-override",
        "scopes_manage",
        "scopes_view",
        "send",
        "stage",
        "sweep-orphaned-twins",
        "switch",
        "transfer",
        "uninstall",
        "unlock",
        "update",
        "verify",
        "view",
        "view-all",
        "view-history",
        "view-sensitive",
        "view-usage",
        "view_admins",
        "view_analytics",
        "view_children",
        "view_details",
        "view_health",
        "view_roles",
        "view_self",
        "view_subTenants",
        "waive",
        "write",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    private static readonly string[] KnownMultiSegmentPrefixes =
    [
        "catalog-pricing.",
        "crm.",
        "datatransfer.",
        "finance.",
        "provider.sales.",
        "sports-core.",
        "system.security",
        "venue.scope",
    ];

    /// <summary>
    /// Resolves a bare resource (single or multi-segment) or a dotted permission code to its canonical
    /// lowercase resource identifier.
    /// </summary>
    public static string ExtractResource(
        string? permissionCodeOrResource,
        IReadOnlyDictionary<string, string>? permissionCodeToResource = null,
        IReadOnlySet<string>? knownResources = null
    )
    {
        if (string.IsNullOrWhiteSpace(permissionCodeOrResource))
        {
            return string.Empty;
        }

        var normalized = permissionCodeOrResource.Trim().ToLowerInvariant();

        if (
            permissionCodeToResource is not null
            && permissionCodeToResource.TryGetValue(normalized, out var mapped)
            && !string.IsNullOrWhiteSpace(mapped)
        )
        {
            return mapped.Trim().ToLowerInvariant();
        }

        if (knownResources is not null && knownResources.Contains(normalized))
        {
            return normalized;
        }

        if (KnownMultiSegmentResources.Contains(normalized))
        {
            return normalized;
        }

        if (normalized.EndsWith(".stage.override", StringComparison.Ordinal))
        {
            return normalized[..^".stage.override".Length];
        }

        var lastDot = normalized.LastIndexOf('.');
        if (lastDot <= 0)
        {
            return normalized;
        }

        var firstDot = normalized.IndexOf('.');
        var suffix = normalized[(lastDot + 1)..];

        if (KnownActions.Contains(suffix))
        {
            return normalized[..lastDot];
        }

        // Preserve two-segment bare resource names under dotted module namespaces (e.g. crm.future_entity).
        if (
            firstDot == lastDot
            && KnownMultiSegmentPrefixes.Any(prefix =>
                normalized.StartsWith(prefix, StringComparison.Ordinal)
            )
        )
        {
            return normalized;
        }

        return normalized[..lastDot];
    }

    /// <summary>
    /// Extracts the canonical resource shared by all permission codes in <paramref name="permissionCodes"/>,
    /// returning <see langword="null"/> if the collection is empty or spans multiple distinct resources.
    /// </summary>
    public static string? TryExtractSingleResource(
        IEnumerable<string> permissionCodes,
        IReadOnlyDictionary<string, string>? permissionCodeToResource = null,
        IReadOnlySet<string>? knownResources = null
    )
    {
        string? single = null;
        foreach (var code in permissionCodes)
        {
            var resolved = ExtractResource(code, permissionCodeToResource, knownResources);
            if (string.IsNullOrEmpty(resolved))
            {
                continue;
            }

            if (single is null)
            {
                single = resolved;
            }
            else if (!string.Equals(single, resolved, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }
        }

        return single;
    }
}
