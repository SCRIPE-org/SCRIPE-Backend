namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module resolver for basic admin information.
/// Implemented by Identity so other modules can validate admin references
/// without depending on Identity.Domain or querying Identity tables directly.
/// </summary>
public interface IAdminInfoResolver
{
    /// <summary>
    /// Resolves an active admin only when the current caller may see that admin
    /// under the supplied permission's data scope.
    /// </summary>
    Task<AdminBasicInfo?> GetAccessibleActiveAdminAsync(
        Guid adminId,
        string permissionCode,
        CancellationToken ct = default
    );

    /// <summary>
    /// Resolves the primary active protected Platform Super Admin identifier
    /// (<c>TenantId == null</c>, <c>IsSuperAdmin == true</c>, <c>IsProtected == true</c>),
    /// or <see langword="null"/> when none has been seeded yet.
    /// </summary>
    Task<Guid?> GetPlatformSuperAdminIdAsync(CancellationToken ct = default) =>
        Task.FromResult<Guid?>(null);

    /// <summary>
    /// Verifies live active/non-deleted status for an administrator without relying on caller data scope
    /// (used by background workers re-validating queued actor snapshots).
    /// </summary>
    Task<bool> IsActiveAdminAsync(Guid adminId, CancellationToken ct = default) =>
        Task.FromResult(true);
}

/// <summary>
/// Minimal admin contact/display data safe for cross-module use.
/// </summary>
public sealed record AdminBasicInfo(
    Guid Id,
    string Username,
    string DisplayName,
    string Email,
    Guid? TenantId,
    string? TenantName,
    bool IsPlatformAdmin
);
