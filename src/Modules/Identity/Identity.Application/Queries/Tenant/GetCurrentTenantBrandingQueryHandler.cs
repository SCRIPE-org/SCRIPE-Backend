using AstraFlow.Mediator;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Localization;
using Identity.Application.Abstractions;
using Identity.Application.DTOs.Tenant;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Configuration;

namespace Identity.Application.Queries.Tenant;

/// <summary>
/// Handler for GetCurrentTenantBrandingQuery
/// </summary>
public sealed class GetCurrentTenantBrandingQueryHandler
    : IRequestHandler<GetCurrentTenantBrandingQuery, Result<PublicTenantBrandingDto>>
{
    private readonly ITenantRepository _tenantRepository;
    private readonly ICustomizationRepository _customizationRepository;
    private readonly ISecurityPolicyService _securityPolicyService;
    private readonly IIdEncryptionService _idEncryption;
    private readonly IConfiguration _configuration;
    private readonly ICurrentUser _currentUser;

    /// <summary>
    /// Initializes a new instance of <see cref="GetCurrentTenantBrandingQueryHandler"/>.
    /// </summary>
    public GetCurrentTenantBrandingQueryHandler(
        ITenantRepository tenantRepository,
        ICustomizationRepository customizationRepository,
        ISecurityPolicyService securityPolicyService,
        IIdEncryptionService idEncryption,
        IConfiguration configuration,
        ICurrentUser currentUser
    )
    {
        _tenantRepository = tenantRepository;
        _customizationRepository = customizationRepository;
        _securityPolicyService = securityPolicyService;
        _idEncryption = idEncryption;
        _configuration = configuration;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Handles <see cref="GetCurrentTenantBrandingQuery"/> and returns the query output.
    /// </summary>
    /// <param name="request">The query request parameters.</param>
    /// <param name="ct">A token to cancel the asynchronous operation.</param>
    /// <returns>A <see cref="Result{T}"/> containing the query execution result.</returns>
    public async Task<Result<PublicTenantBrandingDto>> Handle(
        GetCurrentTenantBrandingQuery request,
        CancellationToken ct
    )
    {
        var tenantId = _currentUser.TenantId;
        if (!tenantId.HasValue)
        {
            // System admin — return canonical platform branding defaults
            var sysSettings = await _customizationRepository.GetSystemSettingsAsync(ct);
            var systemPolicy = await _securityPolicyService.GetPasswordPolicyAsync(null, ct);
            return Result<PublicTenantBrandingDto>.Success(
                GovernedAuthBrandingProjector.BuildPlatformDefaultBranding(
                    sysSettings,
                    _configuration["Branding:PlatformName"] ?? "SCRIPE",
                    systemPolicy,
                    mode: "system"
                )
            );
        }

        var tenant = await _tenantRepository.GetByIdWithSettingsAsync(tenantId.Value, ct);
        if (tenant == null || tenant.IsDeleted || !tenant.IsActive)
            return Error.NotFound(ErrorCodes.NotFound, "Tenant not found");

        var settings = tenant.Settings
            ?? await _securityPolicyService.GetEffectiveTenantSettingsAsync(tenantId.Value, ct);
        var systemDefaults = await _customizationRepository.GetSystemSettingsAsync(ct);
        var passwordPolicy = await _securityPolicyService.GetPasswordPolicyAsync(
            tenantId.Value,
            ct
        );
        return Result<PublicTenantBrandingDto>.Success(
            GovernedAuthBrandingProjector.BuildPublishedTenantBranding(
                tenant,
                settings,
                systemDefaults,
                _idEncryption.Encrypt(tenant.Id),
                passwordPolicy,
                mode: "my",
                verifiedDomain: null,
                status: null,
                statusReason: null,
                page: null,
                includeAdminOverrideMetadata: true
            )
        );
    }
}
