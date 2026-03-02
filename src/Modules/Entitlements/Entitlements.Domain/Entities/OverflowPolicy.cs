namespace Entitlements.Domain.Entities;

/// <summary>
/// Defines what happens when a tenant's current resources exceed the new edition's limits
/// during a downgrade or edition change.
/// </summary>
public enum OverflowPolicy
{
    /// <summary>Block the edition change entirely — admin must manually remove excess resources first.</summary>
    Block = 0,

    /// <summary>Allow the change but mark excess resources as frozen (read-only).</summary>
    GracefulFreeze = 1,

    /// <summary>Allow the change and soft-deactivate excess resources (LIFO order).</summary>
    SoftDeactivate = 2,
}
