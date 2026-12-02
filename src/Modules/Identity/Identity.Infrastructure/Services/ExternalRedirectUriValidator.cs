using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Domain.Entities;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// <see cref="IExternalRedirectUriValidator"/> backed by platform configuration (<c>Tenancy</c>, <c>Cors:AllowedOrigins</c>),
/// verified active tenant domains, the current request origin, and (Development only) <c>localhost</c> / <c>*.localhost</c>.
/// Production only ever accepts <c>https</c>; userinfo (<c>user@host</c>) is always rejected.
/// </summary>
public sealed class ExternalRedirectUriValidator : IExternalRedirectUriValidator
{
    private readonly TenancySettings _tenancy;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;
    private readonly ITenantDomainRepository _domainRepository;
    private readonly IHttpContextAccessor _httpContextAccessor;

    /// <summary>
    /// Initializes a new instance of <see cref="ExternalRedirectUriValidator"/>.
    /// </summary>
    public ExternalRedirectUriValidator(
        IOptions<TenancySettings> tenancy,
        IConfiguration configuration,
        IHostEnvironment environment,
        ITenantDomainRepository domainRepository,
        IHttpContextAccessor httpContextAccessor
    )
    {
        _tenancy = tenancy.Value;
        _configuration = configuration;
        _environment = environment;
        _domainRepository = domainRepository;
        _httpContextAccessor = httpContextAccessor;
    }

    /// <inheritdoc />
    public async Task<bool> IsAllowedAsync(string? redirectUri, CancellationToken ct = default)
    {
        if (
            string.IsNullOrWhiteSpace(redirectUri)
            || redirectUri.Length > 2000
            || !Uri.TryCreate(redirectUri, UriKind.Absolute, out var uri)
            || !string.IsNullOrEmpty(uri.UserInfo)
        )
        {
            return false;
        }

        var isDev = _environment.IsDevelopment() || _environment.IsEnvironment("Testing");
        if (uri.Scheme != Uri.UriSchemeHttps && !(isDev && uri.Scheme == Uri.UriSchemeHttp))
            return false;

        var host = uri.Host.ToLowerInvariant();

        if (isDev && (host == "localhost" || host.EndsWith(".localhost", StringComparison.Ordinal)))
            return true;

        if (
            MatchesOrigin(uri, _tenancy.FrontendBaseUrl)
            || (isDev && MatchesOrigin(uri, _tenancy.DevFrontendBaseUrl))
        )
        {
            return true;
        }

        if (MatchesPlatformHost(uri, host, _tenancy.PlatformDomain, isDev))
            return true;

        var request = _httpContextAccessor.HttpContext?.Request;
        if (
            request is not null
            && request.Host.HasValue
            && string.Equals(uri.Scheme, request.Scheme, StringComparison.OrdinalIgnoreCase)
            && string.Equals(
                uri.Authority,
                request.Host.ToString(),
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return true;
        }

        var corsOrigins = _configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (corsOrigins.Any(allowed => MatchesCorsEntry(uri, allowed)))
            return true;

        if (!isDev && !uri.IsDefaultPort)
            return false;

        var domain = await _domainRepository.GetActiveVerifiedByDomainAsync(host, ct);
        return IsVerifiedActiveTenantDomain(domain);
    }

    private static bool IsVerifiedActiveTenantDomain(TenantDomain? domain) =>
        domain
            is {
                IsVerified: true,
                IsDeleted: false,
                IsActive: true,
                Tenant: { IsActive: true, IsDeleted: false, IsSuspended: false }
            };

    private static bool MatchesPlatformHost(
        Uri uri,
        string host,
        string? rawPlatformDomain,
        bool isDev
    )
    {
        if (!isDev && !uri.IsDefaultPort)
            return false;

        var platformDomain = rawPlatformDomain?.Trim().TrimEnd('.').ToLowerInvariant();
        if (string.IsNullOrEmpty(platformDomain))
            return false;

        // Support both root ("scripe.org") and workspace-prefixed ("admin.scripe.org") Tenancy:PlatformDomain values.
        var rootDomain =
            platformDomain.StartsWith("admin.", StringComparison.Ordinal)
            && platformDomain.IndexOf('.', "admin.".Length) >= 0
                ? platformDomain["admin.".Length..]
                : platformDomain;
        var adminWorkspaceDomain = $"admin.{rootDomain}";

        if (
            string.Equals(host, platformDomain, StringComparison.Ordinal)
            || string.Equals(host, $"auth.{rootDomain}", StringComparison.Ordinal)
            || string.Equals(host, adminWorkspaceDomain, StringComparison.Ordinal)
            || string.Equals(host, $"www.{rootDomain}", StringComparison.Ordinal)
        )
        {
            return true;
        }

        var workspaceSuffix = "." + adminWorkspaceDomain;
        if (
            host.Length > workspaceSuffix.Length
            && host.EndsWith(workspaceSuffix, StringComparison.Ordinal)
        )
        {
            var tenantCode = host[..^workspaceSuffix.Length];
            return IsValidSingleDnsLabel(tenantCode);
        }

        return false;
    }

    private static bool MatchesOrigin(Uri uri, string? configuredBase) =>
        !string.IsNullOrWhiteSpace(configuredBase)
        && Uri.TryCreate(configuredBase, UriKind.Absolute, out var allowed)
        && string.Equals(uri.Scheme, allowed.Scheme, StringComparison.OrdinalIgnoreCase)
        && string.Equals(uri.Authority, allowed.Authority, StringComparison.OrdinalIgnoreCase);

    private static bool MatchesCorsEntry(Uri uri, string? entry)
    {
        if (string.IsNullOrWhiteSpace(entry))
            return false;

        if (!entry.Contains('*', StringComparison.Ordinal))
            return MatchesOrigin(uri, entry);

        // Wildcard entries ("https://*.admin.scripe.org") match a single strict sub-domain label only.
        var separator = entry.IndexOf("://", StringComparison.Ordinal);
        if (separator < 0)
            return false;

        var scheme = entry[..separator];
        var hostPattern = entry[(separator + 3)..].TrimEnd('/');
        if (!hostPattern.StartsWith("*.", StringComparison.Ordinal))
            return false;

        var suffix = hostPattern[1..].ToLowerInvariant();
        var host = uri.Host.ToLowerInvariant();
        if (
            !string.Equals(uri.Scheme, scheme, StringComparison.OrdinalIgnoreCase)
            || !uri.IsDefaultPort
            || host.Length <= suffix.Length
            || !host.EndsWith(suffix, StringComparison.Ordinal)
        )
        {
            return false;
        }

        var singleLabel = host[..^suffix.Length];
        return IsValidSingleDnsLabel(singleLabel);
    }

    private static bool IsValidSingleDnsLabel(string label)
    {
        if (string.IsNullOrEmpty(label) || label.Length > 63)
            return false;

        for (var i = 0; i < label.Length; i++)
        {
            var c = label[i];
            var isAlnum = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9');
            if ((i == 0 || i == label.Length - 1) ? !isAlnum : (!isAlnum && c != '-'))
                return false;
        }

        return true;
    }
}
