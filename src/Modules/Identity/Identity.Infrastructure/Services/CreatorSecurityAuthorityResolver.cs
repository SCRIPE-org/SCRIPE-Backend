using Core.Application.Abstractions;
using Core.Application.RowLevelSecurity;
using Core.Domain.RowLevelSecurity;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Authoritative Identity-side resolver for API key creator security.
/// Atomically checks active tenant, active creator, creator-to-tenant binding (home tenant or
/// active <c>TenantMembership</c> for tenantless platform creators), strips protected roles and
/// platform-only permissions, and fails closed (<see cref="CreatorAuthorityStatus.Unavailable"/>)
/// on any dependency outage.
/// </summary>
public sealed class CreatorSecurityAuthorityResolver : ILocalCreatorSecurityAuthorityResolver
{
    private static readonly HashSet<string> ExcludedProtectedRoles = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "SUPER_USER",
        "SYSTEM_SUPER_USER",
        "PLATFORM_SUPER_USER",
    };

    private readonly IUserRepository userRepository;
    private readonly ITenantRepository tenantRepository;
    private readonly ITenantMembershipContextResolver membershipContextResolver;
    private readonly IPermissionRepository permissionRepository;
    private readonly IUserSecurityService securityService;
    private readonly IRlsElevationScope? rlsElevation;

    public CreatorSecurityAuthorityResolver(
        IUserRepository userRepository,
        ITenantRepository tenantRepository,
        ITenantMembershipContextResolver membershipContextResolver,
        IPermissionRepository permissionRepository,
        IUserSecurityService securityService,
        IRlsElevationScope? rlsElevation = null
    )
    {
        this.userRepository = userRepository;
        this.tenantRepository = tenantRepository;
        this.membershipContextResolver = membershipContextResolver;
        this.permissionRepository = permissionRepository;
        this.securityService = securityService;
        this.rlsElevation = rlsElevation;
    }

    /// <inheritdoc />
    public async Task<CreatorAuthorityResult> ResolveForApiKeyAsync(
        Guid tenantId,
        Guid creatorId,
        CancellationToken ct = default
    )
    {
        if (tenantId == Guid.Empty || creatorId == Guid.Empty)
        {
            return CreatorAuthorityResult.TenantMismatch();
        }

        try
        {
            using var _ = rlsElevation?.Begin(
                RlsElevationReason.PreAuthLookup,
                "CreatorSecurityAuthorityResolver.ResolveForApiKey"
            );

            if (!await tenantRepository.IsActiveTenantAsync(tenantId, ct))
            {
                return CreatorAuthorityResult.TenantInactive();
            }

            var creator = await userRepository.GetWithRolesAsync(creatorId, ct);
            if (creator is null || creator.IsDeleted || !creator.IsActive)
            {
                return CreatorAuthorityResult.CreatorInactive();
            }

            // Query IPermissionRepository directly (never IUserPermissionCache, which swallows
            // exceptions and returns an empty set) so DB outages fail closed with Unavailable (503).
            var rawPlatformOnlyCodes = await permissionRepository.GetPlatformOnlyCodesAsync(ct);
            if (rawPlatformOnlyCodes is null)
            {
                return CreatorAuthorityResult.Unavailable();
            }

            var platformOnlyCodes = new HashSet<string>(
                rawPlatformOnlyCodes,
                StringComparer.OrdinalIgnoreCase
            );

            IReadOnlyList<string> sourceRoles;
            IEnumerable<string> sourcePermissions;
            IReadOnlyDictionary<string, List<string>> sourceRestrictedFields;
            IReadOnlyDictionary<string, string> sourcePermissionScopes;

            if (creator.TenantId.HasValue)
            {
                if (creator.TenantId.Value != tenantId)
                {
                    return CreatorAuthorityResult.TenantMismatch();
                }

                if (
                    creator.Tenant is not null
                    && (!creator.Tenant.IsActive || creator.Tenant.IsDeleted || creator.Tenant.IsSuspended)
                )
                {
                    return CreatorAuthorityResult.TenantInactive();
                }

                var tokenData = securityService.ExtractTokenData(creator);
                sourceRoles = tokenData.Roles;
                sourcePermissions = tokenData.Permissions;
                sourceRestrictedFields = tokenData.RestrictedFields;
                sourcePermissionScopes = tokenData.PermissionScopes;
            }
            else
            {
                // Tenantless platform creators MUST resolve through ITenantMembershipContextResolver
                // so EffectiveRoleCode, target-tenant TenantPermissions, and group FLS apply — never
                // granting global platform UserRoles inside tenantId.
                var membershipCtx = await membershipContextResolver.ResolveAsync(
                    creatorId,
                    tenantId,
                    ct
                );
                if (membershipCtx is null)
                {
                    return CreatorAuthorityResult.TenantMismatch();
                }

                sourceRoles = membershipCtx.Roles;
                sourcePermissions = membershipCtx.Permissions;
                sourceRestrictedFields =
                    membershipCtx.RestrictedFields
                    ?? new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
                sourcePermissionScopes =
                    membershipCtx.PermissionScopes
                    ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            }

            var roles = sourceRoles
                .Where(r => !string.IsNullOrWhiteSpace(r) && !ExcludedProtectedRoles.Contains(r))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var permissions = sourcePermissions
                .Where(p => !platformOnlyCodes.Contains(p))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return new CreatorAuthorityResult(
                CreatorAuthorityStatus.Authorized,
                roles,
                permissions,
                sourceRestrictedFields.ToDictionary(
                    kvp => kvp.Key,
                    kvp => new List<string>(kvp.Value),
                    StringComparer.OrdinalIgnoreCase
                ),
                sourcePermissionScopes.ToDictionary(
                    kvp => kvp.Key,
                    kvp => kvp.Value,
                    StringComparer.OrdinalIgnoreCase
                ),
                platformOnlyCodes.ToArray()
            );
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return CreatorAuthorityResult.Unavailable();
        }
    }
}
