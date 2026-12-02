namespace CustomFields.Application.Abstractions;

/// <summary>
/// Wave 1 Step 1.4 (design: pre-plan analysis C8/C9). Single source of truth for
/// the per-entity-type read-cutover flag name -- IFeatureChecker has no entity-type
/// axis of its own, so this composes one distinct feature name per entity type.
/// Every such name must be registered in CustomFieldsFeatureProvider before it can
/// be enabled for any tenant (FeatureSeeder only seeds names declared in code); an
/// unregistered name resolves to IsEnabledAsync == false, the safe default (old
/// shape stays authoritative).
/// </summary>
public static class CustomFieldsCutoverFlags
{
    public static string FlagNameFor(string entityTypeKey) =>
        $"CustomFields.Cutover.{entityTypeKey}";
}
