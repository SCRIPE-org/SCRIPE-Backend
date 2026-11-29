using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Localization;

namespace Entitlements.Application.Services;

/// <summary>
/// Shared tenant-ownership and platform-scope authorization helper for Entitlements handlers
/// and controllers. Enforces <see cref="IPermissionChecker.CanAccessTenantAsync"/>, membership-context
/// boundaries, and fail-closed encrypted tenant ID resolution.
/// </summary>
public static class EntitlementsTenantAccessGuard
{
    /// <summary>
    /// Verifies that the active principal is permitted to operate on <paramref name="targetTenantId"/>.
    /// Returns <see langword="null"/> when authorized, or a standardized failure <see cref="Error"/>.
    /// </summary>
    public static async Task<Error?> EnsureCanAccessTenantAsync(
        Guid targetTenantId,
        IPermissionChecker? permissionChecker,
        ICurrentUser? currentUser,
        CancellationToken ct = default
    )
    {
        if (targetTenantId == Guid.Empty)
        {
            return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
        }

        if (currentUser is null && permissionChecker is null)
        {
            return null;
        }

        if (currentUser is not null)
        {
            if (!currentUser.IsAuthenticated)
            {
                return Error.Unauthorized(
                    ErrorCodes.NotAuthenticated,
                    "Authentication is required."
                );
            }

            if (currentUser.IsSystemProtectedAdmin)
            {
                return null;
            }

            if (currentUser.IsMembershipContext)
            {
                return currentUser.ContextTenantId == targetTenantId
                    ? null
                    : Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "You do not have access to this tenant."
                    );
            }
        }

        if (permissionChecker is not null)
        {
            return await permissionChecker.CanAccessTenantAsync(targetTenantId, ct)
                ? null
                : Error.Forbidden(ErrorCodes.Forbidden, "You do not have access to this tenant.");
        }

        if (
            currentUser is not null
            && (
                !currentUser.CanAccessTenant(targetTenantId)
                || (
                    currentUser.EffectiveTenantId.HasValue
                    && currentUser.EffectiveTenantId.Value != targetTenantId
                )
            )
        )
        {
            return Error.Forbidden(ErrorCodes.Forbidden, "You do not have access to this tenant.");
        }

        return null;
    }

    /// <summary>
    /// Verifies that a platform-wide query (omitting a tenant filter) is only executed in a
    /// platform-scoped administrator context — never by a tenant-scoped admin or membership session.
    /// </summary>
    public static Error? EnsurePlatformScope(
        IPermissionChecker? permissionChecker,
        ICurrentUser? currentUser
    )
    {
        if (currentUser is not null)
        {
            if (!currentUser.IsAuthenticated)
            {
                return Error.Unauthorized(
                    ErrorCodes.NotAuthenticated,
                    "Authentication is required."
                );
            }

            if (
                currentUser.ClaimTenantId.HasValue
                || currentUser.EffectiveTenantId.HasValue
                || currentUser.IsMembershipContext
            )
            {
                return Error.Forbidden(
                    ErrorCodes.Forbidden,
                    "Platform-wide access requires a platform-scoped administrator context."
                );
            }
        }

        if (permissionChecker is not null && permissionChecker.GetCurrentTenantId().HasValue)
        {
            return Error.Forbidden(
                ErrorCodes.Forbidden,
                "Platform-wide access requires a platform-scoped administrator context."
            );
        }

        return null;
    }

    /// <summary>
    /// Decrypts an optional encrypted tenant ID filter and enforces tenant-ownership or
    /// platform-wide scoping. Non-empty malformed/unencrypted IDs are rejected with a validation
    /// error rather than silently coerced to <see langword="null"/>.
    /// </summary>
    public static async Task<Result<Guid?>> ResolveScopedTenantIdAsync(
        string? encryptedTenantId,
        IIdEncryptionService? idEncryption,
        IPermissionChecker? permissionChecker,
        ICurrentUser? currentUser,
        bool forceCallerTenantWhenOmitted,
        CancellationToken ct = default
    )
    {
        if (!string.IsNullOrWhiteSpace(encryptedTenantId))
        {
            var decrypted = idEncryption?.TryDecrypt(encryptedTenantId);
            if (decrypted is null || decrypted.Value == Guid.Empty)
            {
                return Error.Validation(ErrorCodes.InvalidId, "Invalid tenant ID.");
            }

            var accessError = await EnsureCanAccessTenantAsync(
                decrypted.Value,
                permissionChecker,
                currentUser,
                ct
            );
            if (accessError is not null)
            {
                return accessError;
            }

            return Result.Success<Guid?>(decrypted.Value);
        }

        if (forceCallerTenantWhenOmitted)
        {
            if (currentUser is not null && !currentUser.IsAuthenticated)
            {
                return Error.Unauthorized(
                    ErrorCodes.NotAuthenticated,
                    "Authentication is required."
                );
            }

            if (currentUser is not null && currentUser.IsMembershipContext)
            {
                return currentUser.ContextTenantId.HasValue
                    ? Result.Success<Guid?>(currentUser.ContextTenantId.Value)
                    : Error.Forbidden(
                        ErrorCodes.Forbidden,
                        "A valid tenant context is required."
                    );
            }

            var callerTenant =
                currentUser?.EffectiveTenantId
                ?? currentUser?.ClaimTenantId
                ?? permissionChecker?.GetCurrentTenantId();
            if (callerTenant.HasValue)
            {
                return Result.Success<Guid?>(callerTenant.Value);
            }

            return Result.Success<Guid?>(null);
        }

        var platformError = EnsurePlatformScope(permissionChecker, currentUser);
        if (platformError is not null)
        {
            return platformError;
        }

        return Result.Success<Guid?>(null);
    }
}
