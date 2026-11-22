namespace Identity.Application.Abstractions;

/// <summary>
/// Verifies a live, audited tenant-context grant for the protected platform administrator.
/// </summary>
public interface ITenantContextGrantVerifier
{
    /// <summary>
    /// Checks whether the specified platform administrator currently holds an active grant for the target tenant.
    /// </summary>
    /// <param name="adminId">The platform administrator ID.</param>
    /// <param name="targetTenantId">The target tenant ID.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns><c>true</c> if an active grant exists; otherwise <c>false</c>.</returns>
    Task<bool> HasActiveGrantAsync(
        Guid adminId,
        Guid targetTenantId,
        CancellationToken ct = default
    );
}
