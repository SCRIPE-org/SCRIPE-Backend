using Core.Application.Settings;
using Identity.Application.Abstractions;
using Identity.Domain.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Identity.Infrastructure.Services;

/// <summary>
/// <see cref="IExternalRedirectUriValidator"/> backed by platform configuration (<c>Tenancy</c>, <c>Cors:AllowedOrigins</c>),
/// the verified tenant domain table, the current request origin, and (Development only) <c>localhost</c> / <c>*.localhost</c>.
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
            return true;

        var platformDomain = _tenancy.PlatformDomain?.Trim().ToLowerInvariant();
        if (
            !string.IsNullOrEmpty(platformDomain)
            && (
                host == platformDomain
                || host.EndsWith("." + platformDomain, StringComparison.Ordinal)
            )
        )
        {
            return true;
        }

        var request = _httpContextAccessor.HttpContext?.Request;
        if (
            request is not null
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

        var domain = await _domainRepository.GetByDomainAsync(host, ct);
        return domain is { IsVerified: true };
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

        // Wildcard entries ("https://*.admin.scripe.org") match strict sub-domains on a label boundary only.
        var separator = entry.IndexOf("://", StringComparison.Ordinal);
        if (separator < 0)
            return false;

        var scheme = entry[..separator];
        var hostPattern = entry[(separator + 3)..].TrimEnd('/');
        if (!hostPattern.StartsWith("*.", StringComparison.Ordinal))
            return false;

        var suffix = hostPattern[1..].ToLowerInvariant(); // ".admin.scripe.org"
        return string.Equals(uri.Scheme, scheme, StringComparison.OrdinalIgnoreCase)
            && uri.IsDefaultPort
            && uri.Host.ToLowerInvariant().EndsWith(suffix, StringComparison.Ordinal)
            && uri.Host.Length > suffix.Length;
    }
}
