using System.Diagnostics.CodeAnalysis;
using Core.Application.Abstractions;
using Identity.Domain.Interfaces;
using UserEntity = Identity.Domain.Entities.User;

namespace Identity.Application.Services;

/// <summary>
/// Resolves the active tenant scope and principal/tenant eligibility for multi-tenant end-user
/// password recovery and email/phone verification workflows, failing closed on invalid explicit
/// encrypted tenant IDs or tenant codes while honoring ambient <see cref="ICurrentUser"/> context.
/// </summary>
internal static class UserAmbientTenantResolver
{
    internal static async Task<(bool IsInvalidExplicitScope, Guid? TenantId)> ResolveAsync(
        string? encryptedTenantId,
        string? tenantCode,
        ICurrentUser? currentUser,
        IIdEncryptionService? idEncryption,
        ITenantRepository? tenantRepository,
        CancellationToken ct
    )
    {
        if (!string.IsNullOrWhiteSpace(encryptedTenantId))
        {
            var decrypted = idEncryption?.TryDecrypt(encryptedTenantId.Trim());
            if (!decrypted.HasValue || decrypted.Value == Guid.Empty)
            {
                return (true, null);
            }

            if (
                tenantRepository is not null
                && !await tenantRepository.IsActiveTenantAsync(decrypted.Value, ct)
            )
            {
                return (true, null);
            }

            return (false, decrypted.Value);
        }

        if (!string.IsNullOrWhiteSpace(tenantCode))
        {
            if (tenantRepository is null)
            {
                return (true, null);
            }

            var tenant = await tenantRepository.GetByCodeAsync(tenantCode.Trim(), ct);
            if (
                tenant is null
                || tenant.IsDeleted
                || !tenant.IsActive
                || tenant.IsSuspended
            )
            {
                return (true, null);
            }

            return (false, tenant.Id);
        }

        var ambientTenantId = currentUser?.ContextTenantId ?? currentUser?.TenantId;
        if (ambientTenantId.HasValue && ambientTenantId.Value != Guid.Empty)
        {
            return (false, ambientTenantId.Value);
        }

        return (false, null);
    }

    internal static async Task<bool> IsEligibleForVerificationAsync(
        [NotNullWhen(true)] UserEntity? user,
        ITenantRepository? tenantRepository,
        CancellationToken ct
    )
    {
        if (user is null || user.IsDeleted || !user.IsActive)
        {
            return false;
        }

        if (user.Tenant is not null)
        {
            return user.Tenant.IsActive && !user.Tenant.IsSuspended && !user.Tenant.IsDeleted;
        }

        if (user.TenantId != Guid.Empty && tenantRepository is not null)
        {
            return await tenantRepository.IsActiveTenantAsync(user.TenantId, ct);
        }

        return true;
    }
}
