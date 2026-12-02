using System.Text.Json;
using Core.Application.Abstractions;
using Core.Application.Common;
using Core.Application.Settings;
using Core.Domain.Entities;
using Identity.Application.Abstractions;
using Identity.Application.Services;
using Identity.Domain.Interfaces;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// Default <see cref="IAuthOriginPolicyEvaluator"/> enforcing origin-to-tenant and
/// platform-origin isolation across password logins and refresh token rotations.
/// </summary>
public sealed class AuthOriginPolicyEvaluator : IAuthOriginPolicyEvaluator
{
    private readonly ITenantDomainRepository _tenantDomainRepository;
    private readonly TenancySettings _tenancySettings;
    private readonly IAuditService? _auditService;

    /// <summary>
    /// Initializes a new instance of <see cref="AuthOriginPolicyEvaluator"/>.
    /// </summary>
    public AuthOriginPolicyEvaluator(
        ITenantDomainRepository tenantDomainRepository,
        IOptions<TenancySettings> tenancySettings,
        IAuditService? auditService = null
    )
    {
        _tenantDomainRepository = tenantDomainRepository;
        _tenancySettings = tenancySettings.Value;
        _auditService = auditService;
    }

    /// <inheritdoc />
    public Task<Error?> ValidateAdminLoginOriginAsync(
        string? requestOrigin,
        Guid? principalTenantId,
        string? principalTenantCode,
        CancellationToken ct = default
    ) =>
        ValidateOriginAsync(
            "AdminLogin",
            requestOrigin,
            principalTenantId,
            principalTenantCode,
            ct
        );

    /// <inheritdoc />
    public Task<Error?> ValidateRefreshOriginAsync(
        string? requestOrigin,
        Guid? principalTenantId,
        string? principalTenantCode,
        bool isAdmin,
        CancellationToken ct = default
    ) =>
        ValidateOriginAsync(
            isAdmin ? "AdminRefresh" : "UserRefresh",
            requestOrigin,
            principalTenantId,
            principalTenantCode,
            ct
        );

    private async Task<Error?> ValidateOriginAsync(
        string operation,
        string? requestOrigin,
        Guid? principalTenantId,
        string? principalTenantCode,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(requestOrigin))
            return null;

        if (!Uri.TryCreate(requestOrigin.Trim(), UriKind.Absolute, out var originUri))
        {
            return await RejectAndAuditAsync(
                operation,
                requestOrigin,
                principalTenantId,
                "Identity.CrossOriginAuthForbidden",
                "Request origin is invalid.",
                ct
            );
        }

        var scheme = originUri.Scheme.ToLowerInvariant();
        if (scheme != "https" && !(scheme == "http" && IsLoopbackHost(originUri.Host)))
        {
            return await RejectAndAuditAsync(
                operation,
                requestOrigin,
                principalTenantId,
                "Identity.CrossOriginAuthForbidden",
                "Insecure authentication origin scheme is not permitted.",
                ct
            );
        }

        var host = originUri.Host.ToLowerInvariant();

        // Central platform origin (e.g. scripe.admin.scripe.org / localhost):
        // Allowed for platform principals and central fallback hosting, EXCEPT never allow if host
        // is actually a tenant's custom domain or another tenant's workspace subdomain.
        if (IsCentralPlatformHost(host))
        {
            return null;
        }

        // Reject non-central hosts unless explicitly bound to this principal's active verified
        // custom TenantDomain or single-label `{tenantCode}.admin.{rootDomain}` workspace subdomain.
        var domainRecord = await _tenantDomainRepository.GetActiveVerifiedByDomainAsync(host, ct);
        if (domainRecord is not null)
        {
            if (
                !principalTenantId.HasValue
                || domainRecord.TenantId != principalTenantId.Value
                || !domainRecord.IsVerified
                || !domainRecord.IsActive
                || domainRecord.IsDeleted
                || domainRecord.Tenant is null
                || !domainRecord.Tenant.IsActive
                || domainRecord.Tenant.IsDeleted
                || domainRecord.Tenant.IsSuspended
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

        var adminMarkerIndex = host.IndexOf(".admin.", StringComparison.Ordinal);
        if (adminMarkerIndex > 0)
        {
            var hostTenantCode = host[..adminMarkerIndex];
            if (
                hostTenantCode.Contains('.', StringComparison.Ordinal)
                || !principalTenantId.HasValue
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

        return await RejectAndAuditAsync(
            operation,
            requestOrigin,
            principalTenantId,
            "CROSS_TENANT_ORIGIN_FORBIDDEN",
            "Authentication from unverified or unauthorized origin is not permitted.",
            ct
        );
    }

    private bool IsCentralPlatformHost(string normalizedHost)
    {
        if (IsLoopbackHost(normalizedHost))
            return true;

        foreach (
            var configuredUrl in new[]
            {
                _tenancySettings.FrontendBaseUrl,
                _tenancySettings.DevFrontendBaseUrl,
            }
        )
        {
            if (
                !string.IsNullOrWhiteSpace(configuredUrl)
                && Uri.TryCreate(configuredUrl.Trim(), UriKind.Absolute, out var uri)
                && string.Equals(uri.Host, normalizedHost, StringComparison.OrdinalIgnoreCase)
            )
            {
                return true;
            }
        }

        return string.Equals(normalizedHost, "scripe.admin.scripe.org", StringComparison.Ordinal)
            || string.Equals(normalizedHost, "admin.scripe.org", StringComparison.Ordinal);
    }

    private static bool IsLoopbackHost(string host) =>
        string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
        || string.Equals(host, "127.0.0.1", StringComparison.Ordinal)
        || string.Equals(host, "::1", StringComparison.Ordinal);

    private async Task<Error> RejectAndAuditAsync(
        string operation,
        string requestOrigin,
        Guid? principalTenantId,
        string code,
        string message,
        CancellationToken ct
    )
    {
        if (_auditService is not null)
        {
            await _auditService.LogSecurityEventAsync(
                AuditEventTypes.AccessDenied,
                JsonSerializer.Serialize(
                    new
                    {
                        Event = "CrossOriginAuthenticationRejected",
                        Operation = operation,
                        RequestOrigin = requestOrigin,
                        PrincipalTenantId = principalTenantId,
                        Code = code,
                    }
                ),
                ct
            );
        }

        return Error.Forbidden(code, message);
    }
}
