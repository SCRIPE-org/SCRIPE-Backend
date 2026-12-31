using System.Security.Claims;
using Core.Application.Abstractions;
using Core.Application.Authorization;
using Core.Application.Common;
using Core.Application.Constants;
using Core.Application.DataExchange;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Core.Infrastructure.Services;

/// <summary>
/// Implementation of ICurrentUser using HttpContext.
/// Identity claims (id, username, user, tenantId, hierarchy_path) come from JWT.
/// Authorization data (roles, permissions, restricted fields, scopes) come from server-side cache.
/// </summary>
public class CurrentUserService : ICurrentUser
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IUserPermissionCache _permissionCache;
    private readonly ITenantHierarchyService? _tenantHierarchyService;
    private readonly IServiceProvider? _serviceProvider;

    public CurrentUserService(
        IHttpContextAccessor httpContextAccessor,
        ILogger<CurrentUserService> logger,
        IIdEncryptionService idEncryptionService,
        IUserPermissionCache permissionCache,
        IServiceProvider serviceProvider
    )
    {
        _httpContextAccessor = httpContextAccessor;
        _permissionCache = permissionCache;
        _serviceProvider = serviceProvider;
    }

    public CurrentUserService(
        IHttpContextAccessor httpContextAccessor,
        ILogger<CurrentUserService> logger,
        IIdEncryptionService idEncryptionService,
        IUserPermissionCache permissionCache,
        ITenantHierarchyService? tenantHierarchyService = null
    )
    {
        _httpContextAccessor = httpContextAccessor;
        _permissionCache = permissionCache;
        _tenantHierarchyService = tenantHierarchyService;
    }

    // Per-request lazy-loaded cache
    private IReadOnlyList<string>? _cachedRoles;
    private HashSet<string>? _cachedPermissions;
    private IReadOnlyDictionary<string, List<string>>? _cachedRestrictedFields;
    private IReadOnlyDictionary<string, string>? _cachedPermissionScopes;
    private IReadOnlyDictionary<string, string>? _cachedPermissionRecordScopes;
    private IReadOnlyList<BoundGrant>? _cachedBoundGrants;
    private DataTransferActorSnapshot? _cachedAmbientSnapshot;
    private bool? _cachedIsSystemProtected;
    private bool _isResolvingPermissions;

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    /// <inheritdoc />
    public bool IsPersonalAccessToken
    {
        get
        {
            if (Ambient is { } ambient)
                return ambient.IsPersonalAccessToken;
            return string.Equals(
                User?.FindFirst("auth_method")?.Value,
                "pat",
                StringComparison.Ordinal
            );
        }
    }

    /// <inheritdoc />
    public bool MustChangePassword =>
        string.Equals(User?.FindFirst("mcp")?.Value, "true", StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public bool RequireMfaEnrollment =>
        string.Equals(
            User?.FindFirst("mfa_enroll")?.Value,
            "true",
            StringComparison.OrdinalIgnoreCase
        );

    /// <inheritdoc />
    public string? PatScopeKey
    {
        get
        {
            if (!IsPersonalAccessToken)
                return null;

            var scopes = GetPatScopes();
            if (scopes.Count == 0)
                return "empty";

            var canonical = string.Join(
                '\n',
                scopes
                    .Select(s => s.Trim().ToLowerInvariant())
                    .OrderBy(s => s, StringComparer.Ordinal)
            );
            var hash = System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(canonical)
            );
            return Convert.ToHexString(hash, 0, 8).ToLowerInvariant();
        }
    }

    private HashSet<string> GetPatScopes() =>
        User?.Claims.Where(c => c.Type == "pat_scope" && !string.IsNullOrWhiteSpace(c.Value))
            .Select(c => c.Value)
            .ToHashSet(StringComparer.OrdinalIgnoreCase)
        ?? [];

    private DataTransferActorSnapshot? Ambient =>
        _httpContextAccessor.HttpContext is null ? DataExchangeAmbientContext.Current : null;

    public Guid? Id
    {
        get
        {
            if (Ambient is { } ambient)
                return ambient.UserId;
            var id = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(id, out var result) ? result : null;
        }
    }

    public Guid? ImpersonatorUserId
    {
        get
        {
            if (Ambient is not null)
                return null;
            var imp = User?.FindFirst("imp")?.Value;
            return Guid.TryParse(imp, out var result) && result != Guid.Empty ? result : null;
        }
    }

    public bool IsImpersonating => ImpersonatorUserId.HasValue;

    public string? Username => Ambient?.Username ?? User?.FindFirst(ClaimTypes.Name)?.Value;

    public bool IsAuthenticated =>
        Ambient is not null || (User?.Identity?.IsAuthenticated ?? false);

    public bool IsOperationalUser =>
        Ambient?.IsOperationalUser ?? AccountPrincipalTypes.HasOperationalUserOrApiKeyClaim(User);

    private Guid? _claimTenantId
    {
        get
        {
            if (Ambient is { } ambient)
                return ambient.ClaimTenantId;
            var tenantId = User?.FindFirst("tenantId")?.Value;
            return Guid.TryParse(tenantId, out var result) ? result : null;
        }
    }

    public Guid? TenantId
    {
        get
        {
            // Auto-Scope: If we are in a "Context" (Drill Down), return that ID.
            // This makes all repositories naturally filter by the context tenant.
            if (ContextTenantId.HasValue)
            {
                return ContextTenantId.Value;
            }

            if (_claimTenantId.HasValue)
            {
                return _claimTenantId.Value;
            }

            // Guest Experience: Scoped to the verified reservation's tenant ONLY for unauthenticated anonymous callers
            if (
                !IsAuthenticated
                && _httpContextAccessor.HttpContext?.Items.TryGetValue(
                    "GuestTenantId",
                    out var guestTenantObj
                ) == true
                && guestTenantObj is Guid guestTenantId
                && guestTenantId != Guid.Empty
            )
            {
                return guestTenantId;
            }

            return null;
        }
    }

    /// <summary>
    /// Raw tenant ID from JWT claim (immutable "Home" tenant).
    /// Use this for structural operations like creating tenants or viewing hierarchy.
    /// </summary>
    public Guid? ClaimTenantId => _claimTenantId;

    public string? TenantHierarchyPath =>
        Ambient?.TenantHierarchyPath ?? User?.FindFirst("hierarchy_path")?.Value;

    public bool IncludeChildTenants
    {
        get
        {
            if (Ambient is { } ambient)
                return !ambient.IsMembershipContext
                    && ambient.IncludeChildTenants
                    && !string.IsNullOrEmpty(ambient.TenantHierarchyPath);

            // Standing TenantMembership grants access solely to the explicit MemberTenantId, never descendants.
            if (IsMembershipContext)
                return false;

            // Security: Only allow hierarchy mode if user HAS a hierarchy path (from InheritToChildren role)
            if (string.IsNullOrEmpty(TenantHierarchyPath))
                return false;

            var header = _httpContextAccessor.HttpContext?.Request.Headers["X-Tenant-Scope"];
            return header?.ToString().Equals("Hierarchy", StringComparison.OrdinalIgnoreCase)
                ?? false;
        }
    }

    private bool IsApiKeyAuthenticated =>
        string.Equals(
            User?.FindFirst("auth_method")?.Value,
            "api_key",
            StringComparison.OrdinalIgnoreCase
        )
        || string.Equals(
            User?.Identity?.AuthenticationType,
            "ApiKeyAuthentication",
            StringComparison.Ordinal
        );

    private ApiKeyEffectiveSecurityContext? ApiKeyContext =>
        IsApiKeyAuthenticated
        && Id.HasValue
        && ClaimTenantId.HasValue
        && _httpContextAccessor.HttpContext?.Items.TryGetValue(
            ApiKeyRequestItemKeys.EffectiveSecurityContext,
            out var obj
        ) == true
        && obj is ApiKeyEffectiveSecurityContext ctx
        && ctx.ApiKeyId == Id.Value
        && ctx.TenantId != Guid.Empty
        && ctx.TenantId == ClaimTenantId.Value
            ? ctx
            : null;

    public bool IsSuperUser =>
        IsOperationalUser
        && !IsMembershipContext
        && !IsApiKeyAuthenticated
        && (HasRole("SUPER_USER") || HasRole("SYSTEM_SUPER_USER"));

    public bool IsMembershipContext =>
        Ambient?.IsMembershipContext
        ?? (
            _httpContextAccessor.HttpContext?.Items.TryGetValue(
                TenantContextRequestItemKeys.ValidatedContextMode,
                out var modeObj
            ) == true
            && string.Equals(
                modeObj as string,
                TenantContextRequestItemKeys.MembershipMode,
                StringComparison.Ordinal
            )
        );

    /// <summary>
    /// The ONE system protected user who bypasses everything.
    /// Computed from: user.IsProtected && user.IsSuperUser && user.TenantId == null.
    /// Loaded from server-side cache — NOT from JWT claims.
    /// </summary>
    public bool IsSystemProtectedUser
    {
        get
        {
            if (IsMembershipContext)
                return false;

            if (Ambient is { } ambient)
                return ambient.IsSystemProtectedUser;

            if (!IsOperationalUser || IsPersonalAccessToken || IsApiKeyAuthenticated)
                return false;

            if (!Id.HasValue)
                return false;
            if (_cachedIsSystemProtected.HasValue)
                return _cachedIsSystemProtected.Value;

            if (_permissionCache.TryGetCachedIsSystemProtectedUser(Id.Value, out var isProtected))
            {
                _cachedIsSystemProtected = isProtected;
                return isProtected;
            }

            return false;
        }
    }

    public Guid? ContextTenantId
    {
        get
        {
            if (Ambient is { } ambient)
            {
                var ambientPermissions = GetAmbientPermissions(ambient);
                return
                    ambient.IsSystemProtectedUser
                    || ambient.IsMembershipContext
                    || (
                        ambient.ContextTenantId.HasValue
                        && ambient.ContextTenantId == ambient.ClaimTenantId
                    )
                    || ambientPermissions.Contains("tenants.drill_down")
                    || ambientPermissions.Contains("identity_context.switch")
                    ? ambient.ContextTenantId
                    : null;
            }

            if (!IsOperationalUser || IsApiKeyAuthenticated)
                return null;

            var context = _httpContextAccessor.HttpContext;
            if (
                context is null
                || !context.Items.TryGetValue(
                    TenantContextRequestItemKeys.ValidatedTenantId,
                    out var value
                )
                || value is not Guid tenantId
                || tenantId == Guid.Empty
            )
            {
                return null;
            }

            // Read middleware-validated context mode directly from HttpContext.Items so
            // membership-scoped Permissions never recurse back through HasPermission -> ContextTenantId.
            if (
                context.Items.TryGetValue(
                    TenantContextRequestItemKeys.ValidatedContextMode,
                    out var modeObj
                ) && modeObj is string mode
            )
            {
                if (
                    string.Equals(
                        mode,
                        TenantContextRequestItemKeys.MembershipMode,
                        StringComparison.Ordinal
                    )
                )
                {
                    return tenantId;
                }

                if (
                    string.Equals(
                        mode,
                        TenantContextRequestItemKeys.DrillDownMode,
                        StringComparison.Ordinal
                    )
                )
                {
                    return IsSystemProtectedUser || HasHomePermissionInternal("tenants.drill_down")
                        ? tenantId
                        : null;
                }

                return null;
            }

            // Fallback when unit tests populate ValidatedTenantId directly in HttpContext.Items.
            return
                IsSystemProtectedUser
                || HasHomePermissionInternal("tenants.drill_down")
                || HasHomePermissionInternal("identity_context.switch")
                ? tenantId
                : null;
        }
    }

    // ======= Authorization data — from server-side cache =======

    public IEnumerable<string> Roles
    {
        get
        {
            if (Ambient is { } ambient)
            {
                SyncAmbientCache(ambient);
                _cachedRoles ??= ambient.Roles;
                return _cachedRoles;
            }

            if (!IsOperationalUser || !Id.HasValue)
                return [];

            if (IsApiKeyAuthenticated)
                return ApiKeyContext?.Roles ?? [];

            if (
                _httpContextAccessor.HttpContext?.Items.TryGetValue(
                    TenantContextRequestItemKeys.EffectiveRoles,
                    out var effectiveRolesObj
                ) == true
                && effectiveRolesObj is IEnumerable<string> effectiveRoles
            )
            {
                return effectiveRoles;
            }

            if (_cachedRoles != null)
                return _cachedRoles;

            if (_permissionCache.TryGetCachedRoles(Id.Value, out var roles) && roles != null)
            {
                _cachedRoles = roles;
                return _cachedRoles;
            }

            return [];
        }
    }

    public IEnumerable<string> Permissions
    {
        get
        {
            if (Ambient is { } ambient)
                return GetAmbientPermissions(ambient);

            if (!IsOperationalUser || !Id.HasValue)
                return [];

            if (IsApiKeyAuthenticated)
                return ApiKeyContext?.Permissions ?? (IEnumerable<string>)[];

            if (IsPersonalAccessToken)
            {
                var patScopes = _cachedPermissions ??= GetPatScopes();
                if (IsMembershipContext)
                {
                    return
                        _httpContextAccessor.HttpContext?.Items.TryGetValue(
                            TenantContextRequestItemKeys.EffectivePermissions,
                            out var membershipPermsObj
                        ) == true
                        && membershipPermsObj is HashSet<string> membershipPermissions
                        ? patScopes.Where(membershipPermissions.Contains).ToArray()
                        : [];
                }

                return patScopes;
            }

            if (
                _httpContextAccessor.HttpContext?.Items.TryGetValue(
                    TenantContextRequestItemKeys.EffectivePermissions,
                    out var effectivePermsObj
                ) == true
                && effectivePermsObj is HashSet<string> effectivePermissions
            )
            {
                return effectivePermissions;
            }

            if (_cachedPermissions != null)
                return _cachedPermissions;

            if (
                _permissionCache.TryGetCachedPermissions(Id.Value, out var permissions)
                && permissions != null
            )
            {
                _cachedPermissions = permissions;
                return _cachedPermissions;
            }

            return [];
        }
    }

    public bool HasPermission(string permission) =>
        IsSystemProtectedUser || HasPermissionInternal(permission);

    private bool HasPermissionInternal(string permission)
    {
        if (Ambient is { } ambient)
            return GetAmbientPermissions(ambient).Contains(permission);

        if (!IsOperationalUser || !Id.HasValue)
            return false;

        if (IsApiKeyAuthenticated)
            return ApiKeyContext?.Permissions.Contains(permission) == true;

        if (IsPersonalAccessToken)
        {
            var patHasScope = (_cachedPermissions ??= GetPatScopes()).Contains(permission);
            if (!patHasScope)
                return false;

            if (IsMembershipContext)
            {
                return _httpContextAccessor.HttpContext?.Items.TryGetValue(
                        TenantContextRequestItemKeys.EffectivePermissions,
                        out var membershipPermsObj
                    ) == true
                    && membershipPermsObj is HashSet<string> membershipPermissions
                    && membershipPermissions.Contains(permission);
            }

            return true;
        }

        if (
            _httpContextAccessor.HttpContext?.Items.TryGetValue(
                TenantContextRequestItemKeys.EffectivePermissions,
                out var effectivePermsObj
            ) == true
            && effectivePermsObj is HashSet<string> effectivePermissions
        )
        {
            return effectivePermissions.Contains(permission);
        }

        return HasHomePermissionInternal(permission);
    }

    private bool HasHomePermissionInternal(string permission)
    {
        if (Ambient is { } ambient)
            return GetAmbientPermissions(ambient).Contains(permission);

        if (!IsOperationalUser || !Id.HasValue)
            return false;
        if (IsApiKeyAuthenticated)
            return ApiKeyContext?.Permissions.Contains(permission) == true;
        if (IsPersonalAccessToken)
        {
            var patHasScope = (_cachedPermissions ??= GetPatScopes()).Contains(permission);
            if (!patHasScope)
                return false;

            if (IsMembershipContext)
            {
                return _httpContextAccessor.HttpContext?.Items.TryGetValue(
                        TenantContextRequestItemKeys.EffectivePermissions,
                        out var membershipPermsObj
                    ) == true
                    && membershipPermsObj is HashSet<string> membershipPermissions
                    && membershipPermissions.Contains(permission);
            }

            return true;
        }
        if (_cachedPermissions != null)
            return _cachedPermissions.Contains(permission);

        if (
            _permissionCache.TryGetCachedPermissions(Id.Value, out var permissions)
            && permissions != null
        )
        {
            _cachedPermissions = permissions;
            return _cachedPermissions.Contains(permission);
        }

        return false;
    }

    private HashSet<string> GetAmbientPermissions(DataTransferActorSnapshot ambient)
    {
        SyncAmbientCache(ambient);

        return _cachedPermissions ??= (
            ambient.EffectivePermissions ?? ambient.Permissions
        ).ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private void SyncAmbientCache(DataTransferActorSnapshot ambient)
    {
        if (!ReferenceEquals(_cachedAmbientSnapshot, ambient))
        {
            _cachedAmbientSnapshot = ambient;
            _cachedRoles = null;
            _cachedPermissions = null;
            _cachedRestrictedFields = null;
            _cachedPermissionScopes = null;
            _cachedPermissionRecordScopes = null;
            _cachedBoundGrants = null;
        }
    }

    public bool HasPermissionForTenant(string permission, Guid? targetTenantId)
    {
        // First check if user has the base permission
        if (!HasPermission(permission))
            return false;

        // System protected user has access to all tenants
        if (IsSystemProtectedUser)
            return true;

        // System-level resources (null tenant) - only system protected user (handled above)
        if (!targetTenantId.HasValue)
            return false;

        // Check if target tenant is accessible
        return CanAccessTenant(targetTenantId);
    }

    public bool CanAccessTenant(Guid? targetTenantId)
    {
        // Null target means system-level - only system protected user
        if (!targetTenantId.HasValue)
            return IsSystemProtectedUser;

        // The system protected user can access every tenant. Keep this aligned
        // with HasPermissionForTenant and DataScopeService, which already grant
        // this principal cross-tenant access.
        if (IsSystemProtectedUser)
            return true;

        // If user has no tenant (and not system protected user), deny access
        if (!TenantId.HasValue && !IsSystemProtectedUser)
            return false;

        // If context tenant is set (system user operating in a tenant), use that
        var effectiveTenant = ContextTenantId ?? TenantId;

        // Exact tenant match
        if (effectiveTenant == targetTenantId)
            return true;

        // Standing TenantMembership grants access solely to the explicit MemberTenantId, never descendants.
        if (IsMembershipContext)
            return false;

        // Hierarchy-based access: check if target is a child tenant
        if (
            IncludeChildTenants
            && !string.IsNullOrEmpty(TenantHierarchyPath)
            && effectiveTenant.HasValue
            && IsDescendantTarget(effectiveTenant.Value, targetTenantId.Value)
        )
        {
            return true;
        }

        return false;
    }

    private bool IsDescendantTarget(Guid effectiveTenantId, Guid targetTenantId)
    {
        var hierarchyService = _tenantHierarchyService
            ?? _serviceProvider?.GetService(typeof(ITenantHierarchyService))
                as ITenantHierarchyService
            ?? _httpContextAccessor.HttpContext?.RequestServices?.GetService(
                typeof(ITenantHierarchyService)
            ) as ITenantHierarchyService;

        if (hierarchyService == null)
            return false;

        var targetPath = hierarchyService
            .GetHierarchyPathAsync(targetTenantId)
            .GetAwaiter()
            .GetResult();
        return !string.IsNullOrEmpty(targetPath) && targetPath.Contains($"/{effectiveTenantId}/");
    }

    public bool HasRole(string role) => Roles.Contains(role, StringComparer.OrdinalIgnoreCase);

    public string? GetClaim(string claimType) => User?.FindFirst(claimType)?.Value;

    /// <summary>
    /// Gets restricted fields for Field-Level Security (FLS).
    /// Loaded from server-side cache (not from JWT claims).
    /// </summary>
    public IReadOnlyDictionary<string, List<string>> RestrictedFields
    {
        get
        {
            if (Ambient is { } ambient && ambient.RestrictedFields is not null)
            {
                SyncAmbientCache(ambient);
                _cachedRestrictedFields ??= ambient.RestrictedFields.ToDictionary(
                    kv => kv.Key,
                    kv => kv.Value.ToList(),
                    StringComparer.OrdinalIgnoreCase
                );
                return _cachedRestrictedFields;
            }

            if (!IsOperationalUser)
                return new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            if (IsApiKeyAuthenticated)
                return ApiKeyContext?.RestrictedFields
                    ?? new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

            if (
                _httpContextAccessor.HttpContext?.Items.TryGetValue(
                    TenantContextRequestItemKeys.ValidatedContextMode,
                    out var modeObj
                ) == true
                && string.Equals(
                    modeObj as string,
                    TenantContextRequestItemKeys.MembershipMode,
                    StringComparison.Ordinal
                )
            )
            {
                if (
                    _httpContextAccessor.HttpContext.Items.TryGetValue(
                        TenantContextRequestItemKeys.EffectiveRestrictedFields,
                        out var effectiveRestrictedObj
                    )
                    && effectiveRestrictedObj
                        is IReadOnlyDictionary<string, List<string>> effectiveRestricted
                )
                {
                    return effectiveRestricted;
                }

                return new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            }

            if (!Id.HasValue || Id.Value == Guid.Empty)
                return new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            if (_isResolvingPermissions)
                return new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            _isResolvingPermissions = true;
            try
            {
                _cachedRestrictedFields ??= _permissionCache
                    .GetRestrictedFieldsAsync(
                        Id.Value,
                        _httpContextAccessor.HttpContext?.RequestAborted ?? default
                    )
                    .GetAwaiter()
                    .GetResult();
                return _cachedRestrictedFields;
            }
            finally
            {
                _isResolvingPermissions = false;
            }
        }
    }

    /// <summary>
    /// Gets permission scope overrides.
    /// Loaded from server-side cache (not from JWT claims).
    /// </summary>
    public IReadOnlyDictionary<string, string> PermissionScopes
    {
        get
        {
            if (Ambient is { } ambient)
            {
                SyncAmbientCache(ambient);
                _cachedPermissionScopes ??= ambient.PermissionScopes is not null
                    ? ambient.PermissionScopes.ToDictionary(
                        kv => kv.Key,
                        kv => kv.Value,
                        StringComparer.OrdinalIgnoreCase
                    )
                    : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                return _cachedPermissionScopes;
            }

            if (!IsOperationalUser)
                return new Dictionary<string, string>();

            if (IsApiKeyAuthenticated)
                return ApiKeyContext?.PermissionScopes
                    ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            if (
                _httpContextAccessor.HttpContext?.Items.TryGetValue(
                    TenantContextRequestItemKeys.ValidatedContextMode,
                    out var modeObj
                ) == true
                && string.Equals(
                    modeObj as string,
                    TenantContextRequestItemKeys.MembershipMode,
                    StringComparison.Ordinal
                )
            )
            {
                if (
                    _httpContextAccessor.HttpContext.Items.TryGetValue(
                        TenantContextRequestItemKeys.EffectivePermissionScopes,
                        out var effectiveScopesObj
                    ) && effectiveScopesObj is IReadOnlyDictionary<string, string> effectiveScopes
                )
                {
                    return effectiveScopes;
                }

                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            if (!Id.HasValue || Id.Value == Guid.Empty)
                return new Dictionary<string, string>();
            if (_isResolvingPermissions)
                return new Dictionary<string, string>();
            _isResolvingPermissions = true;
            try
            {
                _cachedPermissionScopes ??= _permissionCache
                    .GetPermissionScopesAsync(Id.Value)
                    .GetAwaiter()
                    .GetResult();
                return _cachedPermissionScopes;
            }
            finally
            {
                _isResolvingPermissions = false;
            }
        }
    }

    /// <summary>
    /// Gets intra-tenant per-action record scopes (Option D Axis 2) from server-side cache or membership context.
    /// </summary>
    public IReadOnlyDictionary<string, string> PermissionRecordScopes
    {
        get
        {
            IReadOnlyDictionary<string, string> resolved;
            if (Ambient is { } ambient)
            {
                SyncAmbientCache(ambient);
                _cachedPermissionRecordScopes ??= ambient.PermissionRecordScopes is not null
                    ? ambient.PermissionRecordScopes.ToDictionary(
                        kv => kv.Key,
                        kv => kv.Value,
                        StringComparer.OrdinalIgnoreCase
                    )
                    : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                resolved = _cachedPermissionRecordScopes;
            }
            else if (!IsOperationalUser)
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }
            else if (IsApiKeyAuthenticated)
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }
            else if (IsMembershipContext)
            {
                if (
                    _httpContextAccessor.HttpContext?.Items.TryGetValue(
                        TenantContextRequestItemKeys.EffectivePermissionRecordScopes,
                        out var effectiveRecordScopesObj
                    ) == true
                    && effectiveRecordScopesObj
                        is IReadOnlyDictionary<string, string> effectiveRecordScopes
                )
                {
                    resolved = effectiveRecordScopes;
                }
                else
                {
                    resolved = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                }
            }
            else if (!Id.HasValue || Id.Value == Guid.Empty || _isResolvingPermissions)
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }
            else
            {
                _isResolvingPermissions = true;
                try
                {
                    _cachedPermissionRecordScopes ??= _permissionCache
                        .GetPermissionRecordScopesAsync(Id.Value)
                        .GetAwaiter()
                        .GetResult();
                    resolved = _cachedPermissionRecordScopes;
                }
                finally
                {
                    _isResolvingPermissions = false;
                }
            }

            if (!IsPersonalAccessToken)
            {
                return resolved;
            }

            var patScopes = GetPatScopes();
            if (patScopes.Count == 0)
            {
                return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            return resolved
                .Where(kv => patScopes.Contains(kv.Key))
                .ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
        }
    }

    /// <summary>
    /// Gets indivisible 8-tuple <see cref="BoundGrant"/> records for DNF evaluation via <see cref="IBoundGrantEvaluator"/>.
    /// </summary>
    public IReadOnlyList<BoundGrant> BoundGrants
    {
        get
        {
            IReadOnlyList<BoundGrant> resolved;
            if (Ambient is { } ambient)
            {
                SyncAmbientCache(ambient);
                _cachedBoundGrants ??= ambient.BoundGrants is not null
                    ? ambient.BoundGrants.ToArray()
                    : Array.Empty<BoundGrant>();
                resolved = _cachedBoundGrants;
            }
            else if (!IsOperationalUser)
            {
                return Array.Empty<BoundGrant>();
            }
            else if (IsApiKeyAuthenticated)
            {
                return Array.Empty<BoundGrant>();
            }
            else if (IsMembershipContext)
            {
                if (
                    _httpContextAccessor.HttpContext?.Items.TryGetValue(
                        TenantContextRequestItemKeys.EffectiveBoundGrants,
                        out var effectiveGrantsObj
                    ) == true
                    && effectiveGrantsObj is IReadOnlyList<BoundGrant> effectiveGrants
                )
                {
                    resolved = effectiveGrants;
                }
                else
                {
                    resolved = Array.Empty<BoundGrant>();
                }
            }
            else if (!Id.HasValue || Id.Value == Guid.Empty || _isResolvingPermissions)
            {
                return Array.Empty<BoundGrant>();
            }
            else
            {
                _isResolvingPermissions = true;
                try
                {
                    _cachedBoundGrants ??= _permissionCache
                        .GetBoundGrantsAsync(Id.Value)
                        .GetAwaiter()
                        .GetResult();
                    resolved = _cachedBoundGrants;
                }
                finally
                {
                    _isResolvingPermissions = false;
                }
            }

            if (!IsPersonalAccessToken)
            {
                return resolved;
            }

            var patScopes = GetPatScopes();
            if (patScopes.Count == 0)
            {
                return Array.Empty<BoundGrant>();
            }

            var hasRestrictedOverrideScope = patScopes.Contains(
                "crm.pipelines.restricted.override"
            );
            return resolved
                .Where(g => patScopes.Contains(g.ActionCode))
                .Select(g =>
                    g with
                    {
                        TenantBinding =
                            g.TenantBinding.Kind == TenantBindingKind.PlatformAll
                            && ClaimTenantId.HasValue
                                ? TenantBinding.Exact(ClaimTenantId.Value)
                                : g.TenantBinding,
                        CeilingApplied = true,
                        AllowsRestrictedResourceOverride =
                            g.AllowsRestrictedResourceOverride && hasRestrictedOverrideScope,
                    }
                )
                .ToArray();
        }
    }

    /// <summary>
    /// Client IP from HttpContext.Connection.RemoteIpAddress.
    /// Handles X-Forwarded-For when behind a reverse proxy (if ForwardedHeaders middleware is enabled).
    /// </summary>
    public string? IpAddress =>
        Ambient?.IpAddress
        ?? _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString();

    /// <summary>
    /// Client User-Agent from Request headers.
    /// </summary>
    public string? UserAgent =>
        Ambient?.UserAgent
        ?? _httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString();
}
