using AstraFlow.Mapper;
using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.User;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Caching.Memory;

namespace Identity.Application.Queries.User;

/// <summary>
/// Handler for GetCurrentPrincipalQuery.
/// Caches the response for 30 seconds to avoid repeated heavy DB projections.
/// </summary>
public sealed partial class GetCurrentPrincipalQueryHandler
    : IRequestHandler<GetCurrentPrincipalQuery, Result<UserResponse>>
{
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUser _currentUser;
    private readonly IMapper _mapper;
    private readonly ILocalizer _l;
    private readonly IMemoryCache _cache;
    private readonly IUserSecurityService _userSecurityService;
    private readonly IUserPermissionCache _permissionCache;
    private readonly IFeatureChecker? _featureChecker;
    private readonly IPermissionCatalogCache? _permissionCatalog;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentPrincipalQueryHandler"/>.
    /// </summary>
    /// <param name="userRepository">Repository for querying operator entities.</param>
    /// <param name="currentUser">Accessor for the currently authenticated principal.</param>
    /// <param name="mapper">Compiled object mapper for projecting domain entities to DTOs.</param>
    /// <param name="localizer">Service for resolving localized messages and error descriptions.</param>
    /// <param name="cache">In-memory cache for storing frequently accessed lookup results.</param>
    /// <param name="userSecurityService">Service for computing operator security posture and credentials.</param>
    /// <param name="permissionCache">Cache service for resolving effective operator permissions.</param>
    /// <param name="featureChecker">Optional live tenant feature checker used to strip disabled module permissions.</param>
    /// <param name="permissionCatalog">Optional in-memory permission catalog for resolving required feature keys.</param>
    public GetCurrentPrincipalQueryHandler(
        IUserRepository userRepository,
        ICurrentUser currentUser,
        IMapper mapper,
        ILocalizer localizer,
        IMemoryCache cache,
        IUserSecurityService userSecurityService,
        IUserPermissionCache permissionCache,
        IFeatureChecker? featureChecker = null,
        IPermissionCatalogCache? permissionCatalog = null
    )
    {
        _userRepository = userRepository;
        _currentUser = currentUser;
        _mapper = mapper;
        _l = localizer;
        _cache = cache;
        _userSecurityService = userSecurityService;
        _permissionCache = permissionCache;
        _featureChecker = featureChecker;
        _permissionCatalog = permissionCatalog;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentPrincipalQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<UserResponse>> Handle(
        GetCurrentPrincipalQuery request,
        CancellationToken ct
    )
    {
        if (_currentUser.Id == null)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["auth.notAuthenticated"]);
        }

        var effectiveTenantScope =
            (
                _currentUser.EffectiveTenantId
                ?? _currentUser.ContextTenantId
                ?? _currentUser.TenantId
            )?.ToString("N") ?? "platform";
        var claimTenantScope = _currentUser.ClaimTenantId?.ToString("N") ?? "platform";
        var hierarchyScope = _currentUser.IncludeChildTenants ? "h1" : "h0";
        var impersonatorScope = _currentUser.IsImpersonating
            ? $"imp={_currentUser.ImpersonatorUserId?.ToString("N") ?? "1"}"
            : "imp=0";
        var contextModeSuffix = _currentUser.IsMembershipContext ? ":membership" : string.Empty;
        var securityContextSuffix = ComputePrincipalContextFingerprint();
        var (globalVer, userVer) = PrincipalResponseCacheHelper.GetStamp(
            _cache,
            _currentUser.Id.Value
        );
        var cacheKey =
            $"user:principal:{_currentUser.Id}:{effectiveTenantScope}:{claimTenantScope}:{hierarchyScope}:{impersonatorScope}{contextModeSuffix}{securityContextSuffix}:v{globalVer}:{userVer}";

        if (_cache.TryGetValue(cacheKey, out UserResponse? cached) && cached != null)
        {
            return cached;
        }

        var user = await _userRepository.GetWithRolesAsync(_currentUser.Id.Value, ct);
        if (user == null)
        {
            return Error.NotFound(ErrorCodes.NotFound, _l.NotFound("user"));
        }

        // Block deactivated, soft-deleted, or non-activated users from fetching active profile
        if (!user.IsActive || user.IsDeleted || !user.IsAccountActivated)
        {
            return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l["auth.accountDeactivated"]);
        }

        // Block users whose tenant has been suspended/canceled/deactivated
        if (user.TenantId.HasValue && user.Tenant != null)
        {
            if (!user.Tenant.IsActive)
            {
                return Error.Unauthorized(
                    ErrorCodes.AccountDeactivated,
                    _l["auth.tenantDeactivated"]
                );
            }

            if (user.Tenant.IsSuspended)
            {
                var isCanceled = user.Tenant.SuspensionType == "Canceled";
                var locKey = isCanceled ? "auth.tenantCanceled" : "auth.tenantSuspended";
                return Error.Unauthorized(ErrorCodes.AccountDeactivated, _l[locKey]);
            }
        }

        // Strict cross-tenant check: the JWT's immutable home tenant (ClaimTenantId) must match
        // the user's home TenantId. During authorized child-tenant drill-down or standing
        // TenantMembership context (validated upstream by TenantContextMiddleware),
        // CurrentUser.TenantId returns ContextTenantId while ClaimTenantId stays on the home tenant.
        var homeTenantId =
            _currentUser.ClaimTenantId
            ?? (_currentUser.ContextTenantId.HasValue ? null : _currentUser.TenantId);
        if (homeTenantId.HasValue && homeTenantId.Value != user.TenantId)
        {
            return Error.Unauthorized(ErrorCodes.NotAuthenticated, _l["auth.notAuthenticated"]);
        }

        // Extract fresh security data and re-prime permission cache (skip priming home cache on PAT/scoped tokens).
        var tokenData = _userSecurityService.ExtractTokenData(user);
        if (!_currentUser.IsPersonalAccessToken)
        {
            _permissionCache.PrimeCache(
                user.Id,
                tokenData.Roles,
                tokenData.Permissions,
                tokenData.RestrictedFields,
                tokenData.PermissionScopes,
                tokenData.IsSystemProtectedUser
            );
        }

        var response = _mapper.Map<UserResponse>(user);

        // Guarantee parity with effective security context:
        // - PAT callers receive only the token's intersected scopes (_currentUser.Permissions).
        // - Membership callers receive target-tenant membership permissions & FLS.
        // - Home/drill-down callers receive fresh tokenData permissions & FLS (never stale fallback on empty).
        var isMembershipContext = _currentUser.IsMembershipContext;
        var isPatCaller = _currentUser.IsPersonalAccessToken;
        var effectivePermissions =
            isMembershipContext || isPatCaller
                ? _currentUser.Permissions.Distinct(StringComparer.OrdinalIgnoreCase).ToList()
                : tokenData.Permissions;

        var effectiveTenantId = _currentUser.EffectiveTenantId ?? user.TenantId;
        if (
            _featureChecker is not null
            && _permissionCatalog is not null
            && effectiveTenantId is { } featureTenantId
            && featureTenantId != Guid.Empty
        )
        {
            var allowPlatformOnly = !_currentUser.ClaimTenantId.HasValue && !isMembershipContext;
            var enabledPermissions = await _permissionCatalog.FilterFeatureEnabledPermissionsAsync(
                effectivePermissions,
                _featureChecker,
                featureTenantId,
                allowPlatformOnly: allowPlatformOnly,
                ct: ct
            );
            effectivePermissions = effectivePermissions
                .Where(enabledPermissions.Contains)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        IReadOnlyDictionary<string, List<string>>? sourceRestrictedFields = isMembershipContext
            ? _currentUser.RestrictedFields
            : tokenData.RestrictedFields;
        var effectiveRestrictedFields = sourceRestrictedFields is not null
            ? new Dictionary<string, List<string>>(
                sourceRestrictedFields.ToDictionary(
                    kv => kv.Key,
                    kv => kv.Value.ToList(),
                    StringComparer.OrdinalIgnoreCase
                ),
                StringComparer.OrdinalIgnoreCase
            )
            : new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        var effectiveRoles = isMembershipContext
            ? _currentUser
                .Roles.Where(r => !string.IsNullOrWhiteSpace(r))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(roleCode => new UserRoleResponse(
                    RoleId: string.Empty,
                    RoleNameEn: roleCode,
                    RoleNameAr: roleCode,
                    RoleCode: roleCode,
                    TenantId: _currentUser.TenantId?.ToString(),
                    TenantName: null,
                    InheritToChildren: false,
                    ExpiresAt: null,
                    IsTenantSuperUser: false,
                    Priority: 999,
                    IsPermissionLocked: false
                ))
                .ToList()
            : response.Roles;

        response = response with
        {
            IsSuperUser = !isMembershipContext && !isPatCaller && response.IsSuperUser,
            // Personal access tokens carry intersected scopes only, never account or membership roles.
            Roles = isPatCaller ? [] : effectiveRoles,
            Permissions = effectivePermissions,
            RestrictedFields = effectiveRestrictedFields,
        };

        _cache.Set(cacheKey, response, TimeSpan.FromSeconds(30));
        return response;
    }
}
