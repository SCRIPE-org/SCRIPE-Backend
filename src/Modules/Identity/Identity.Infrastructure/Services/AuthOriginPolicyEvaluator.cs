using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Default <see cref="IAuthOriginPolicyEvaluator"/> enforcing origin-to-tenant,
/// central auth origin, and Workforce/Consumer isolation across logins and refresh rotations.
/// </summary>
public sealed partial class AuthOriginPolicyEvaluator : IAuthOriginPolicyEvaluator
{
    private readonly ITenantDomainRepository _tenantDomainRepository;
    private readonly TenancySettings _tenancySettings;
    private readonly IAuditService? _auditService;
    private readonly IHostEnvironment? _hostEnvironment;
    private readonly ICacheService? _cache;

    /// <summary>
    /// Initializes a new instance of <see cref="AuthOriginPolicyEvaluator"/>.
    /// </summary>
    public AuthOriginPolicyEvaluator(
        ITenantDomainRepository tenantDomainRepository,
        IOptions<TenancySettings> tenancySettings,
        IAuditService? auditService = null,
        IHostEnvironment? hostEnvironment = null,
        ICacheService? cache = null
    )
    {
        _tenantDomainRepository = tenantDomainRepository;
        _tenancySettings = tenancySettings.Value;
        _auditService = auditService;
        _hostEnvironment = hostEnvironment;
        _cache = cache;
    }

    /// <inheritdoc />
    public Task<Error?> ValidateUserLoginOriginAsync(
        string? requestOrigin,
        Guid? principalTenantId,
        string? principalTenantCode,
        CancellationToken ct = default
    ) =>
        ValidateOriginAsync(
            "UserLogin",
            requestOrigin,
            principalTenantId,
            principalTenantCode,
            isOperationalUser: true,
            ct
        );

    /// <inheritdoc />
    public Task<Error?> ValidateCustomerAccountLoginOriginAsync(
        string? requestOrigin,
        Guid? principalTenantId,
        string? principalTenantCode,
        CancellationToken ct = default
    ) =>
        ValidateOriginAsync(
            "CustomerAccountLogin",
            requestOrigin,
            principalTenantId,
            principalTenantCode,
            isOperationalUser: false,
            ct
        );

    /// <inheritdoc />
    public Task<Error?> ValidateRefreshOriginAsync(
        string? requestOrigin,
        Guid? principalTenantId,
        string? principalTenantCode,
        bool isOperationalUser,
        CancellationToken ct = default
    ) =>
        ValidateOriginAsync(
            isOperationalUser ? "UserRefresh" : "CustomerAccountRefresh",
            requestOrigin,
            principalTenantId,
            principalTenantCode,
            isOperationalUser,
            ct
        );

    private async Task<Error?> ValidateOriginAsync(
        string operation,
        string? requestOrigin,
        Guid? principalTenantId,
        string? principalTenantCode,
        bool isOperationalUser,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(requestOrigin))
            return null;

        if (
            !AuthOriginValidation.TryParseStrictOrigin(
                requestOrigin,
                out var originUri,
                out var canonicalOrigin,
                allowTrailingSlash: false
            ) || originUri is null
        )
        {
            return await RejectAndAuditAsync(
                operation,
                requestOrigin,
                principalTenantId,
                "CROSS_TENANT_ORIGIN_FORBIDDEN",
                "Request origin is invalid or insecure.",
                ct
            );
        }

        var includeDevOrigin =
            _hostEnvironment is not null
            && (_hostEnvironment.IsDevelopment() || _hostEnvironment.IsEnvironment("Testing"));

        if (originUri.Scheme != Uri.UriSchemeHttps && !includeDevOrigin)
        {
            return await RejectAndAuditAsync(
                operation,
                requestOrigin,
                principalTenantId,
                "CROSS_TENANT_ORIGIN_FORBIDDEN",
                "Non-HTTPS authentication origin is not permitted outside Development/Testing.",
                ct
            );
        }

        var host =
            originUri.HostNameType == UriHostNameType.IPv6
                ? originUri.Host
                : originUri.Host.ToLowerInvariant();
        var isHttpsDefaultPort =
            string.Equals(originUri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)
            && originUri.IsDefaultPort;

        // Verified custom domain lookup evaluated BEFORE central fallback so misconfigured
        // central URLs can never override verified custom-domain tenant ownership.
        var domainSnapshot = await ResolveDomainPolicySnapshotAsync(host, ct);
        if (domainSnapshot.Found)
        {
            if (
                !isHttpsDefaultPort
                || !principalTenantId.HasValue
                || domainSnapshot.TenantId != principalTenantId.Value
                || !domainSnapshot.IsVerified
                || !domainSnapshot.IsActive
                || domainSnapshot.IsDeleted
                || !domainSnapshot.TenantFound
                || !domainSnapshot.TenantIsActive
                || domainSnapshot.TenantIsDeleted
                || domainSnapshot.TenantIsSuspended
            )
            {
                return await RejectAndAuditAsync(
                    operation,
                    requestOrigin,
                    principalTenantId,
                    "CROSS_TENANT_ORIGIN_FORBIDDEN",
                    "Custom domain origin is not active or does not belong to the authenticated tenant.",
                    ct
                );
            }

            return null;
        }

        // Tenant workspace subdomain `{tenantCode}.admin.{rootDomain}` validated against
        // configured PlatformDomain, blocking lookalikes (e.g. `ahly.admin.evil.com`).
        if (
            AuthOriginValidation.TryExtractWorkspaceSubdomainTenant(
                host,
                _tenancySettings.PlatformDomain,
                out var hostTenantCode
            )
        )
        {
            if (!isHttpsDefaultPort)
            {
                return await RejectAndAuditAsync(
                    operation,
                    requestOrigin,
                    principalTenantId,
                    "CROSS_TENANT_ORIGIN_FORBIDDEN",
                    "Workspace origin must use the standard HTTPS port.",
                    ct
                );
            }

            var isInternalWorkspace = string.Equals(
                hostTenantCode,
                "scripe",
                StringComparison.OrdinalIgnoreCase
            );
            if (isInternalWorkspace && isOperationalUser)
            {
                var centralKind = AuthOriginValidation.ClassifyCentralOrigin(
                    originUri,
                    canonicalOrigin,
                    _tenancySettings,
                    includeDevOrigin
                );
                if (centralKind != CentralOriginKind.None)
                    return null;
            }

            if (
                !principalTenantId.HasValue
                || string.IsNullOrWhiteSpace(principalTenantCode)
                || !string.Equals(
                    hostTenantCode,
                    principalTenantCode.Trim(),
                    StringComparison.OrdinalIgnoreCase
                )
            )
            {
                return await RejectAndAuditAsync(
                    operation,
                    requestOrigin,
                    principalTenantId,
                    "CROSS_TENANT_ORIGIN_FORBIDDEN",
                    "Workspace origin does not belong to the authenticated principal.",
                    ct
                );
            }

            return null;
        }

        // Exact configured central origin matching (`AuthBaseUrl` / `GetEffectiveAuthBaseUrl()`,
        // `FrontendBaseUrl`, Dev-only `DevFrontendBaseUrl`, `admin.scripe.org`, `scripe.admin.scripe.org`).
        var matchedCentralKind = AuthOriginValidation.ClassifyCentralOrigin(
            originUri,
            canonicalOrigin,
            _tenancySettings,
            includeDevOrigin
        );
        if (matchedCentralKind != CentralOriginKind.None)
        {
            if (matchedCentralKind == CentralOriginKind.UserPortal && !isOperationalUser)
            {
                return await RejectAndAuditAsync(
                    operation,
                    requestOrigin,
                    principalTenantId,
                    "CROSS_TENANT_ORIGIN_FORBIDDEN",
                    "Consumer principals cannot authenticate from a useristrative portal origin.",
                    ct
                );
            }

            if (!isOperationalUser && !principalTenantId.HasValue)
            {
                return await RejectAndAuditAsync(
                    operation,
                    requestOrigin,
                    principalTenantId,
                    "CROSS_TENANT_ORIGIN_FORBIDDEN",
                    "Consumer principals require a valid tenant scope.",
                    ct
                );
            }

            return null;
        }

        return await RejectAndAuditAsync(
            operation,
            requestOrigin,
            principalTenantId,
            "CROSS_TENANT_ORIGIN_FORBIDDEN",
            "Authentication from unverified or unauthorized origin is not permitted.",
            ct
        );
    }
}
