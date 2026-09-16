namespace CustomFields.Application.Abstractions;

/// <summary>
/// Wave 1 Step 1.4 config-driven kill switch for the read-cutover flag mechanism,
/// independent of IFeatureChecker's own availability. Two of this codebase's three
/// IFeatureChecker implementations (NoOpFeatureChecker, HttpFeatureChecker) fail OPEN
/// -- return true -- when Entitlements infrastructure is unreachable or not deployed,
/// which would otherwise cut over every entity type for every tenant the moment
/// Entitlements has any outage, with zero operator action. Defaults to false (safe:
/// stays on the old shape) regardless of what IFeatureChecker says, unless an operator
/// explicitly sets "CustomFields:Cutover:Enabled": true in that environment's
/// configuration -- a deploy-time action, not a runtime DB toggle, and independent of
/// Entitlements' own health.
/// </summary>
public sealed class CustomFieldsCutoverOptions
{
    public bool Enabled { get; set; }
}
