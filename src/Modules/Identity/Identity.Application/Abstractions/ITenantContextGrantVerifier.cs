namespace Identity.Application.Abstractions;

/// <summary>
/// Verifies a live, audited tenant-context grant for the protected platform administrator.
/// </summary>
public interface ITenantContextGrantVerifier
{
    Task<bool> HasActiveGrantAsync(
        Guid adminId,
        Guid targetTenantId,
        CancellationToken ct = default
    );
}
