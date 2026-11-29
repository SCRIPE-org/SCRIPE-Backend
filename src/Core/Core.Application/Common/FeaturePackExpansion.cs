namespace Core.Application.Common;

/// <summary>
/// Canonical product-pack feature expansion rules shared by runtime feature checking
/// and permission-sync map generation so a tenant never observes divergent feature states.
/// </summary>
public static class FeaturePackExpansion
{
    /// <summary>
    /// Expands the unified Venue capability pack (<c>Venue.Enabled == "true"</c>) to include
    /// default pricing and finance enablement flags using non-destructive <c>TryAdd</c> semantics
    /// so explicit edition settings and <c>TenantFeatureOverride</c> values always retain precedence.
    /// </summary>
    /// <param name="features">Mutable feature map keyed case-insensitively by feature name.</param>
    public static void ApplyVenuePackDefaults(IDictionary<string, string> features)
    {
        ArgumentNullException.ThrowIfNull(features);

        if (
            !TryGetFeatureValue(features, "Venue.Enabled", out var venueEnabled)
            || !string.Equals(venueEnabled, "true", StringComparison.OrdinalIgnoreCase)
        )
        {
            return;
        }

        TryAddCaseInsensitive(features, "CatalogPricing.Enabled", "true");
        TryAddCaseInsensitive(features, "CatalogPricing.DynamicRules.Enabled", "true");
        TryAddCaseInsensitive(features, "CatalogPricing.TaxesDiscounts.Enabled", "true");
        TryAddCaseInsensitive(features, "Finance.Enabled", "true");
    }

    private static bool TryGetFeatureValue(
        IDictionary<string, string> features,
        string key,
        out string? value
    )
    {
        if (features.TryGetValue(key, out value))
            return true;

        foreach (var entry in features)
        {
            if (string.Equals(entry.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                value = entry.Value;
                return true;
            }
        }

        value = null;
        return false;
    }

    private static void TryAddCaseInsensitive(
        IDictionary<string, string> features,
        string key,
        string defaultValue
    )
    {
        foreach (var existingKey in features.Keys)
        {
            if (string.Equals(existingKey, key, StringComparison.OrdinalIgnoreCase))
                return;
        }

        features[key] = defaultValue;
    }
}
