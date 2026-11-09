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
