namespace Entitlements.Domain.Enums;

/// <summary>
/// Distinguishes external commercial customer editions from internal company editions.
/// </summary>
public enum EditionScope
{
    /// <summary>External commercial customer plan.</summary>
    Commercial = 0,

    /// <summary>Internal company plan (e.g., scripe-internal).</summary>
    Internal = 1,
}
