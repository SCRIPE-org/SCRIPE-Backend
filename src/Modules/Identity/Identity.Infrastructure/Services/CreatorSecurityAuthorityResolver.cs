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
public sealed class CreatorSecurityAuthorityResolver(
    IUserRepository userRepository,
    ITenantRepository tenantRepository,
    ITenantMembershipRepository tenantMembershipRepository,
    IUserSecurityService securityService,
    IUserPermissionCache permissionCache,
    IRlsElevationScope? rlsElevation = null
) : ILocalCreatorSecurityAuthorityResolver
{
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
            }
            else
            {
                // Tenantless platform creators must hold an active standing membership for tenantId;
                // never authorize an unbound tenantless creator silently.
                if (!await tenantMembershipRepository.ExistsActiveAsync(creatorId, tenantId, ct))
                {
                    return CreatorAuthorityResult.TenantMismatch();
                }
            }

            var platformOnlyCodes = await permissionCache.GetPlatformOnlyPermissionCodesAsync(ct);
            if (platformOnlyCodes is null)
            {
                return CreatorAuthorityResult.Unavailable();
            }

            var tokenData = securityService.ExtractTokenData(creator);
            var roles = tokenData
                .Roles.Where(r =>
                    !string.IsNullOrWhiteSpace(r)
                    && !string.Equals(r, "SUPER_USER", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(r, "SYSTEM_SUPER_USER", StringComparison.OrdinalIgnoreCase)
                )
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            var permissions = tokenData
                .Permissions.Where(p => !platformOnlyCodes.Contains(p))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            return new CreatorAuthorityResult(
                CreatorAuthorityStatus.Authorized,
                roles,
                permissions,
                tokenData.RestrictedFields.ToDictionary(
                    kvp => kvp.Key,
                    kvp => new List<string>(kvp.Value),
                    StringComparer.OrdinalIgnoreCase
                ),
                tokenData.PermissionScopes.ToDictionary(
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
