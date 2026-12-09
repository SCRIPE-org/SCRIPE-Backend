using Core.Application.Common;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Infrastructure-backed <see cref="ITenantOriginOwnershipValidator"/> delegating to
/// <see cref="PostMfaHandoffHelper.ValidateTenantOriginOwnershipAsync"/> with <see cref="ITenantDomainRepository"/>.
/// </summary>
public sealed class TenantOriginOwnershipValidator : ITenantOriginOwnershipValidator
{
    private readonly ITenantDomainRepository? _tenantDomainRepository;
    private readonly TenancySettings? _tenancySettings;

    /// <summary>Initializes a new instance of <see cref="TenantOriginOwnershipValidator"/>.</summary>
    public TenantOriginOwnershipValidator(
        ITenantDomainRepository? tenantDomainRepository = null,
        IOptions<TenancySettings>? tenancySettings = null
    )
    {
        _tenantDomainRepository = tenantDomainRepository;
        _tenancySettings = tenancySettings?.Value;
    }

    /// <inheritdoc />
    public Task<Error?> ValidateAsync(
        Uri originUri,
        Guid? principalTenantId,
        string? principalTenantCode,
        CancellationToken ct = default
    ) =>
        PostMfaHandoffHelper.ValidateTenantOriginOwnershipAsync(
            originUri,
            principalTenantId,
            principalTenantCode,
            _tenantDomainRepository,
            ct,
            _tenancySettings
        );
}
