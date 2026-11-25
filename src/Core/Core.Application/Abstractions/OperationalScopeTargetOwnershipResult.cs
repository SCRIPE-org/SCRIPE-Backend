namespace Core.Application.Abstractions;

/// <summary>
/// Result returned by <see cref="IOperationalScopeTargetOwnershipVerifier"/> indicating whether a
/// target operational entity belongs to the active tenant and its resolved hierarchy coordinates.
/// </summary>
/// <param name="BelongsToTenant">True when the target exists, is not deleted, and is owned by the tenant.</param>
/// <param name="TargetCoordinates">Optional hierarchy coordinates used for caller scope-ceiling checks.</param>
public sealed record OperationalScopeTargetOwnershipResult(
    bool BelongsToTenant,
    OperationalScopeTarget? TargetCoordinates = null
);
