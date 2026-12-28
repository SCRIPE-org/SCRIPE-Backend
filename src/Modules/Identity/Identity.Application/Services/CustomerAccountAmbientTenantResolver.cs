using Core.Application.Abstractions;
using Identity.Domain.Interfaces;
using CustomerAccountEntity = Identity.Domain.Entities.CustomerAccount;

namespace Identity.Application.Services;

/// <summary>
/// Resolves the active tenant scope and principal/tenant eligibility for multi-tenant customer account
/// password recovery and email/phone verification workflows, failing closed on invalid explicit
/// encrypted tenant IDs or tenant codes while honoring ambient <see cref="ICurrentUser"/> context.
/// </summary>
internal static class CustomerAccountAmbientTenantResolver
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
            if (tenant is null || tenant.IsDeleted || !tenant.IsActive || tenant.IsSuspended)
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
        CustomerAccountEntity? customerAccount,
        ITenantRepository? tenantRepository,
        CancellationToken ct
    )
    {
        if (customerAccount is null || customerAccount.IsDeleted || !customerAccount.IsActive)
        {
            return false;
        }

        if (customerAccount.Tenant is not null)
        {
            return customerAccount.Tenant.IsActive
                && !customerAccount.Tenant.IsSuspended
                && !customerAccount.Tenant.IsDeleted;
        }

        if (customerAccount.TenantId != Guid.Empty && tenantRepository is not null)
        {
            return await tenantRepository.IsActiveTenantAsync(customerAccount.TenantId, ct);
        }

        return true;
    }
}
