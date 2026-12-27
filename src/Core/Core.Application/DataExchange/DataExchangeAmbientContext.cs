using Core.Application.Abstractions;
using Core.Application.Authorization;

namespace Core.Application.DataExchange;

/// <summary>
/// Captured identity and tenant context snapshot carried safely from an HTTP request into an
/// IAutoRegisteredJob background worker without relying on HttpContext.
/// </summary>
public sealed record DataTransferActorSnapshot(
    Guid UserId,
    string Username,
    bool IsOperationalUser,
    bool IsSuperUser,
    bool IsSystemProtectedUser,
    Guid? ClaimTenantId,
    Guid? ContextTenantId,
    string? TenantHierarchyPath,
    bool IncludeChildTenants,
    string? IpAddress,
    string? UserAgent,
    IReadOnlyList<string> Roles,
    HashSet<string> Permissions,
    bool IsMembershipContext = false,
    Dictionary<string, List<string>>? RestrictedFields = null,
    Dictionary<string, string>? PermissionScopes = null,
    bool CanViewSensitiveCustomFields = false,
    HashSet<string>? EffectivePermissions = null,
    bool IsPersonalAccessToken = false,
    IReadOnlyDictionary<string, string>? PermissionRecordScopes = null,
    IReadOnlyList<BoundGrant>? BoundGrants = null,
    DateTime? CapturedAtUtc = null,
    Guid? PatId = null,
    string? TokenJti = null,
    DateTime? TokenIssuedAtUtc = null
);

/// <summary>
/// AsyncLocal ambient actor context inspected by CurrentUserService when HttpContext is absent.
/// </summary>
public static class DataExchangeAmbientContext
{
    private static readonly AsyncLocal<DataTransferActorSnapshot?> _current = new();

    public static DataTransferActorSnapshot? Current => _current.Value;

    public static IDisposable Begin(DataTransferActorSnapshot snapshot)
    {
        var prior = _current.Value;
        _current.Value = snapshot;
        return new RestoreScope(prior);
    }

    public static DataTransferActorSnapshot? Capture(ICurrentUser currentUser)
    {
        if (!currentUser.Id.HasValue || !currentUser.IsAuthenticated)
            return null;

        var effectivePermissions = currentUser.Permissions.ToHashSet(
            StringComparer.OrdinalIgnoreCase
        );
        var restrictedFields = currentUser.RestrictedFields.ToDictionary(
            kv => kv.Key,
            kv => kv.Value.ToList(),
            StringComparer.OrdinalIgnoreCase
        );
        var permissionScopes = currentUser.PermissionScopes.ToDictionary(
            kv => kv.Key,
            kv => kv.Value,
            StringComparer.OrdinalIgnoreCase
        );
        var canViewSensitive =
            currentUser.IsSystemProtectedUser
            || effectivePermissions.Contains("custom-fields.view-sensitive")
            || currentUser.HasPermission("custom-fields.view-sensitive");

        var permissionRecordScopes = currentUser.PermissionRecordScopes.ToDictionary(
            kv => kv.Key,
            kv => kv.Value,
            StringComparer.OrdinalIgnoreCase
        );
        var boundGrants = currentUser.BoundGrants.ToArray();
        var patId =
            Guid.TryParse(currentUser.GetClaim("pat_id"), out var parsedPatId)
            && parsedPatId != Guid.Empty
                ? parsedPatId
                : (Guid?)null;
        var tokenJti = currentUser.GetClaim("jti");
        tokenJti = string.IsNullOrWhiteSpace(tokenJti) ? null : tokenJti.Trim();
        var tokenIssuedAtUtc = ResolveTokenIssuedAtUtc(currentUser);

        return new DataTransferActorSnapshot(
            UserId: currentUser.Id.Value,
            Username: currentUser.Username ?? "system",
            IsOperationalUser: currentUser.IsOperationalUser,
            IsSuperUser: currentUser.IsSuperUser,
            IsSystemProtectedUser: currentUser.IsSystemProtectedUser,
            ClaimTenantId: currentUser.ClaimTenantId,
            ContextTenantId: currentUser.ContextTenantId,
            TenantHierarchyPath: currentUser.TenantHierarchyPath,
            IncludeChildTenants: currentUser.IncludeChildTenants,
            IpAddress: currentUser.IpAddress,
            UserAgent: currentUser.UserAgent,
            Roles: currentUser.Roles.ToArray(),
            Permissions: effectivePermissions,
            IsMembershipContext: currentUser.IsMembershipContext,
            RestrictedFields: restrictedFields,
            PermissionScopes: permissionScopes,
            CanViewSensitiveCustomFields: canViewSensitive,
            EffectivePermissions: new HashSet<string>(
                effectivePermissions,
                StringComparer.OrdinalIgnoreCase
            ),
            IsPersonalAccessToken: currentUser.IsPersonalAccessToken,
            PermissionRecordScopes: permissionRecordScopes,
            BoundGrants: boundGrants,
            CapturedAtUtc: DateTime.UtcNow,
            PatId: patId,
            TokenJti: tokenJti,
            TokenIssuedAtUtc: tokenIssuedAtUtc
        );
    }

    private static DateTime? ResolveTokenIssuedAtUtc(ICurrentUser currentUser)
    {
        var preciseIat = currentUser.GetClaim("scripe_iat_ms");
        if (long.TryParse(preciseIat, out var iatMs))
            return DateTimeOffset.FromUnixTimeMilliseconds(iatMs).UtcDateTime;

        var iat = currentUser.GetClaim("iat");
        if (long.TryParse(iat, out var iatSec))
            return DateTimeOffset.FromUnixTimeSeconds(iatSec).UtcDateTime;

        return null;
    }

    private sealed class RestoreScope(DataTransferActorSnapshot? prior) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                _current.Value = prior;
                _disposed = true;
            }
        }
    }
}

/// <summary>
/// Suppresses per-row EntityChangeAuditCommittedEvent Outbox rows during bulk DataExchange commits
/// while preserving aggregate domain events and chunk-level audit summaries.
/// </summary>
public static class BulkAuditScope
{
    private static readonly AsyncLocal<bool> _isActive = new();

    public static bool IsActive => _isActive.Value;

    public static IDisposable Begin()
    {
        var prior = _isActive.Value;
        _isActive.Value = true;
        return new RestoreScope(prior);
    }

    private sealed class RestoreScope(bool prior) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (!_disposed)
            {
                _isActive.Value = prior;
                _disposed = true;
            }
        }
    }
}

/// <summary>
/// HttpContext.Items keys used by handlers that enforce Field-Level Security themselves (e.g. DataTransfer exports).
/// </summary>
public static class FieldLevelSecurityKeys
{
    public const string SelfEnforced = "Scripe.FieldProjection.SelfEnforced";
}
