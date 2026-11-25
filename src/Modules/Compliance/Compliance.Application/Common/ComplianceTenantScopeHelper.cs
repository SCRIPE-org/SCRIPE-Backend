using Core.Application.Abstractions;

namespace Compliance.Application.Common;

/// <summary>
/// Centralizes caller tenant-scope resolution for Compliance DSR commands and queries,
/// ensuring platform-level (global) scope is reserved strictly for genuine platform administrators.
/// </summary>
public static class ComplianceTenantScopeHelper
{
    /// <summary>
    /// Returns <see langword="true"/> when the caller is a non-drilled, non-membership platform
    /// super administrator or system-protected administrator.
    /// </summary>
    public static bool IsPlatformCaller(ICurrentUser currentUser) =>
        !currentUser.ClaimTenantId.HasValue
        && !currentUser.EffectiveTenantId.HasValue
        && !currentUser.IsMembershipContext
        && (currentUser.IsSystemProtectedAdmin || currentUser.IsSuperAdmin);

    /// <summary>
    /// Resolves the caller's effective tenant boundary: <see langword="null"/> for genuine platform
    /// callers, the active tenant identifier for tenant-scoped or drilled-down callers, or
    /// <see cref="Guid.Empty"/> when no valid tenant scope is present (fail-closed).
    /// </summary>
    public static Guid? ResolveScopedTenantId(ICurrentUser currentUser)
    {
        if (IsPlatformCaller(currentUser))
        {
            return null;
        }

        return currentUser.EffectiveTenantId ?? currentUser.TenantId ?? Guid.Empty;
    }

    /// <summary>
    /// Determines whether the authenticated caller is permitted to review, confirm, or cancel
    /// a DSR belonging to <paramref name="dsrTenantId"/>.
    /// </summary>
    public static bool CanAccessDsr(ICurrentUser currentUser, Guid? dsrTenantId)
    {
        var scopedTenantId = ResolveScopedTenantId(currentUser);
        if (scopedTenantId == Guid.Empty)
        {
            return false;
        }

        return dsrTenantId == scopedTenantId;
    }
}
