namespace Core.Application.Abstractions.Connections;

/// <summary>
/// Deterministic resolution tier that selected a connection binding.
/// </summary>
public enum ConnectionResolutionTier
{
    /// <summary>Resolved from an immutable historical operation pin.</summary>
    PinnedOperation = 0,

    /// <summary>Resolved from an explicit authorized connection or account selection.</summary>
    ExplicitSelection = 1,

    /// <summary>Resolved from a unique purpose-bound connection.</summary>
    PurposeBinding = 2,

    /// <summary>Resolved from an explicitly permitted unique tenant default.</summary>
    TenantDefault = 3,

    /// <summary>Resolved from an explicitly allowed platform-managed connection.</summary>
    PlatformManaged = 4,
}
