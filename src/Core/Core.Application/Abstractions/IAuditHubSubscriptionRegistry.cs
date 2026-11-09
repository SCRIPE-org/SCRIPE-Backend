namespace Core.Application.Abstractions;

/// <summary>
/// Tracks authorized AuditHub group subscriptions so permission-cache invalidation
/// can remove existing connections from groups without defining a second auth policy.
/// </summary>
public interface IAuditHubSubscriptionRegistry
{
    AuditHubAuthorizationRevision CaptureAuthorizationRevision(Guid adminId);

    Task<bool> TryAddAuthorizedSubscriptionAsync(
        Guid adminId,
        string connectionId,
        string groupName,
        AuditHubAuthorizationRevision revision,
        DateTime? expiresAt = null,
        CancellationToken ct = default
    );

    Task RemoveSubscriptionAsync(
        string connectionId,
        string groupName,
        CancellationToken ct = default
    );

    Task RemoveConnectionAsync(string connectionId);

    void RequestAdminRevocation(Guid adminId);

    void RequestAllRevocation();
}

/// <summary>
/// A revision captured before checking current Identity permissions. Registration
/// fails if a permission invalidation occurred while the connection was joining.
/// </summary>
public readonly record struct AuditHubAuthorizationRevision(
    long GlobalRevision,
    long AdminRevision
);
