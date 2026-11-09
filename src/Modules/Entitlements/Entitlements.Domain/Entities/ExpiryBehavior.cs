namespace Entitlements.Domain.Entities;

/// <summary>What happens when a limited-time subscription expires or is suspended.</summary>
/// <summary>
/// Represents the ExpiryBehavior type.
/// </summary>
public enum ExpiryBehavior
{
    /// <summary>Downgrade to edition's FallbackEdition on expiry (if available, else suspend).</summary>
    Fallback = 0,

    /// <summary>Fully suspend tenant on expiry (deactivate admins, lock access).</summary>
    Suspend = 1,
}
