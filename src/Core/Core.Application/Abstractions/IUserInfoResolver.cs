namespace Core.Application.Abstractions;

/// <summary>
/// Cross-module resolver for basic user information.
/// Implemented by Identity so other modules can validate user references
/// without depending on Identity.Domain or querying Identity tables directly.
/// </summary>
public interface IUserInfoResolver
{
    /// <summary>
    /// Resolves an active user only when the current caller may see that user
    /// under the supplied permission's data scope.
    /// </summary>
    Task<UserBasicInfo?> GetAccessibleActiveUserAsync(
        Guid userId,
        string permissionCode,
        CancellationToken ct = default
    );

    /// <summary>
    /// Resolves the primary active protected Platform Super User identifier
    /// (<c>TenantId == null</c>, <c>IsSuperUser == true</c>, <c>IsProtected == true</c>),
    /// or <see langword="null"/> when none has been seeded yet.
    /// </summary>
    Task<Guid?> GetPlatformSuperUserIdAsync(CancellationToken ct = default) =>
        Task.FromResult<Guid?>(null);

    /// <summary>
    /// Verifies live active/non-deleted status for an operator without relying on caller data scope
    /// (used by background workers re-validating queued actor snapshots).
    /// </summary>
    Task<bool> IsActiveUserAsync(Guid userId, CancellationToken ct = default) =>
        Task.FromResult(true);
}

/// <summary>
/// Minimal user contact/display data safe for cross-module use.
/// </summary>
public sealed record UserBasicInfo(
    Guid Id,
    string Username,
    string DisplayName,
    string Email,
    Guid? TenantId,
    string? TenantName,
    bool IsPlatformUser
);
