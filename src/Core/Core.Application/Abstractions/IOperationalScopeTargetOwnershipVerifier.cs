namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module contract implemented by operational modules (e.g., OrganizationCore for <c>Site</c>,
/// Venue for <c>Facility</c> and <c>Resource</c>) to verify that a scalar target ID belongs to
/// the active tenant before <c>Identity</c> persists an operational scope grant.
/// </summary>
public interface IOperationalScopeTargetOwnershipVerifier
{
    /// <summary>
    /// Verifies ownership of <paramref name="targetId"/> under <paramref name="tenantId"/> when this
    /// verifier owns <paramref name="targetKind"/>. Returns <see langword="null"/> if this verifier
    /// does not handle <paramref name="targetKind"/>.
    /// </summary>
    Task<OperationalScopeTargetOwnershipResult?> VerifyAsync(
        Guid tenantId,
        string targetKind,
        Guid targetId,
        CancellationToken ct = default
    );
}
